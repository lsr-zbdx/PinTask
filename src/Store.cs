using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace PinTask
{
    public class Todo
    {
        public bool Starred;
        // Pending work points at the existing history, never a second copy of a title or note.
        public string TimeState="", TimeJob="", TimeNext="", TimeRef="", TimeSource="", TimeWhy="", TimeRoute="", TimeMode="";
        public int TimeTry=0, TimeBase=-1;
        // The original text is visible and editable in Note. Only the unchanged
        // prefix is excluded from future time scans, so old deadlines stay inert.
        public int OriginalChars;
        internal string ActiveNote{get{return Note.Substring(OriginalChars);}}
        internal int RetainedChars(string text){
            return OriginalChars>0 && text.Length>=OriginalChars &&
                String.CompareOrdinal(Note,0,text,0,OriginalChars)==0?OriginalChars:0;
        }
        internal string ActivePart(string text){return text.Substring(RetainedChars(text));}
        public string Id = "", Text = "", Note = "", Created = "", Updated = "", Done = "",
            Deleted = "", Reminder = "", Notified = "", Origin = "", Archived = "";
    }

    public class Entry
    {
        public int OriginalChars;
        internal string ActiveNote{get{return Note.Substring(OriginalChars);}}
        public string Time = "", Action = "", Id = "", Text = "", Note = "", Reminder = "";
    }

    public class Model
    {
        public List<Todo> Tasks = new List<Todo>();
        public List<Entry> Events = new List<Entry>();
        // A single ID, independent of window pinning and the visible row numbers.
        public string BottomTaskId = "";
        public double Left, Top, Width = 340, Opacity = 0.92;
        // Logical Windows dimensions. Zero height keeps the original content sizing.
        public double BoardScale = 1, BoardHeight;
        public bool NotifyPopup = true, NotifyTray, AdaptiveInk = true, PassClicks;
        public bool Pinned = true, Dark, AutoWidth = true, Positioned, Ordered = true;
    }

    // Use one Store instance for the lifetime of the application. Loading never writes.
    public class Store
    {
        private readonly string directory, path, daily;
        private readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = Int32.MaxValue };
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        private byte[] primary, lastGood;
        private bool loaded;
        public string Warning { get; private set; }

        public Store(string directory)
        {
            this.directory = Path.GetFullPath(directory);
            path = Path.Combine(this.directory, "tasks.json");
            daily = Path.Combine(this.directory, "backups");
            Warning = "";
        }

        private IEnumerable<string> Candidates()
        {
            yield return path;
            yield return path + ".bak";
            if (Directory.Exists(daily))
                foreach (string name in Directory.GetFiles(daily, "tasks-????-??-??.json")
                    .OrderByDescending(f => f, StringComparer.Ordinal))
                    yield return name;
        }

        private static byte[] ReadIfPresent(string file)
        {
            try { return File.ReadAllBytes(file); }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }

        public Model Load()
        {
            loaded = false;
            Warning = "";
            primary = lastGood = null;
            Exception invalid = null;
            foreach (string file in Candidates())
            {
                byte[] bytes = ReadIfPresent(file);
                if (bytes == null) continue;
                if (file == path) primary = bytes;
                Model model;
                try { model = Decode(bytes); }
                catch (Exception ex)
                {
                    if (ex is OutOfMemoryException) throw;
                    if (invalid == null) invalid = ex;
                    continue;
                }
                if (file != path)
                    Warning = "主数据文件缺失或损坏，已读取备份 " + Path.GetFileName(file) + "。请核对最近的记录。";
                lastGood = bytes;
                loaded = true;
                return model;
            }
            if (invalid != null)
                throw new InvalidDataException("待办数据和备份均无法读取，已停止写入以保护原始文件。", invalid);
            loaded = true;
            return new Model();
        }

        private static void Require(bool condition)
        {
            if (!condition) throw new InvalidDataException("待办文件内容不完整或格式异常。");
        }

        // Reject missing fields and type coercion before JSON defaults can mask damage.
        private static void Shape(object value, Type type)
        {
            var obj = value as IDictionary<string, object>;
            var fields = type.GetFields();
            Require(obj != null && obj.Count == fields.Length);
            foreach (var field in fields)
            {
                object item;
                Require(obj.TryGetValue(field.Name, out item) && item != null);
                Type t = field.FieldType;
                if (t == typeof(string)) Require(item is string);
                else if (t == typeof(bool)) Require(item is bool);
                else if (t == typeof(int)) Require(item is int);
                else if (t == typeof(double))
                    Require(item is int || item is long || item is decimal || item is double);
                else
                {
                    Require(item is IList);
                    foreach (object row in (IList)item) Shape(row, t.GetGenericArguments()[0]);
                }
            }
        }

        private static void DateField(string s, bool allowDay)
        {
            if (s == "") return;
            DateTime parsed;
            Require(DateTime.TryParseExact(s, allowDay && s.Length == 10 ? "yyyy-MM-dd" : "yyyy-MM-dd HH:mm:ss",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed));
        }

        private Model Decode(byte[] bytes)
        {
            object root = json.DeserializeObject(Utf8.GetString(bytes).TrimStart('\uFEFF'));
            var objectMap = root as IDictionary<string,object>;
            // Only legacy files need conversion. After the first save the array IS the manual order.
            bool legacy = objectMap != null && !objectMap.ContainsKey("Ordered");
            if (legacy) objectMap.Add("Ordered",true);
            if (objectMap != null && !objectMap.ContainsKey("BottomTaskId")) objectMap.Add("BottomTaskId","");
            // v1 and v2 never recorded presentation preferences or favourites.
            if (objectMap != null && !objectMap.ContainsKey("NotifyPopup") && !objectMap.ContainsKey("NotifyTray")
                && !objectMap.ContainsKey("AdaptiveInk") && !objectMap.ContainsKey("PassClicks")) {
                objectMap.Add("NotifyPopup",true);
                objectMap.Add("NotifyTray",false);
                objectMap.Add("AdaptiveInk",true);
                objectMap.Add("PassClicks",false);
                object rows;
                if(objectMap.TryGetValue("Tasks", out rows) && rows is IList)
                    foreach(object row in (IList)rows) {
                        var task = row as IDictionary<string,object>;
                        if(task!=null && !task.ContainsKey("Starred"))task.Add("Starred",false);
                    }
            }
            if (objectMap != null && !objectMap.ContainsKey("BoardScale") && !objectMap.ContainsKey("BoardHeight"))
            {
                objectMap.Add("BoardScale", 1);
                objectMap.Add("BoardHeight", 0);
            }
            object tasks;
            if(objectMap!=null&&objectMap.TryGetValue("Tasks",out tasks)&&tasks is IList){
                foreach(object raw in (IList)tasks){
                    var row=raw as IDictionary<string,object>;
                    if(row==null||row.ContainsKey("TimeState"))continue;
                    foreach(string name in new[]{"TimeState","TimeJob","TimeNext","TimeRef","TimeSource","TimeWhy","TimeRoute","TimeMode"})
                        if(!row.ContainsKey(name))row.Add(name,"");
                    if(!row.ContainsKey("TimeTry"))row.Add("TimeTry",0);
                    if(!row.ContainsKey("TimeBase"))row.Add("TimeBase",-1);
                }
            }
            // v3.4 and earlier had no original-title prefix.
            foreach(string group in new[]{"Tasks","Events"}){
                object all;
                if(objectMap==null||!objectMap.TryGetValue(group,out all)||!(all is IList))continue;
                foreach(object raw in (IList)all){
                    var row=raw as IDictionary<string,object>;
                    if(row!=null&&!row.ContainsKey("OriginalChars"))row.Add("OriginalChars",0);
                }
            }
            Shape(root, typeof(Model));
            Model model = json.ConvertToType<Model>(root);
            Require(model.Width > 0 && model.Width < Double.PositiveInfinity &&
                model.BoardScale >= .6 && model.BoardScale <= 2 &&
                model.BoardHeight >= 0 && model.BoardHeight < Double.PositiveInfinity &&
                model.Opacity >= 0 && model.Opacity <= 1 &&
                !Double.IsInfinity(model.Left) && !Double.IsInfinity(model.Top) &&
                !Double.IsNaN(model.Left) && !Double.IsNaN(model.Top));
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (Todo t in model.Tasks)
            {
                Require(!String.IsNullOrWhiteSpace(t.Id) && ids.Add(t.Id) && !String.IsNullOrWhiteSpace(t.Text));
                Require(t.OriginalChars>=0&&t.OriginalChars<=t.Note.Length);
                DateField(t.Created, false);
                DateField(t.Updated, false);
                DateField(t.Done, true);
                DateField(t.Deleted, false);
                DateField(t.Reminder, false);
                DateField(t.Notified, false);
                DateField(t.Archived, true);
                DateField(t.TimeNext,false);DateField(t.TimeRef,false);
                Require(t.TimeTry>=0&&t.TimeBase>=-1&&t.TimeBase<model.Events.Count);
            }
            Require(model.BottomTaskId == "" || ids.Contains(model.BottomTaskId));
            foreach (Entry e in model.Events)
            {
                Require(e.OriginalChars>=0&&e.OriginalChars<=e.Note.Length);
                DateField(e.Time, true);
                DateField(e.Reminder, false);
            }
            if (legacy) {
                var submitted = new Dictionary<string,int>(StringComparer.Ordinal);
                for(int i=0;i<model.Events.Count;i++)
                    if(model.Events[i].Action=="新建"&&!submitted.ContainsKey(model.Events[i].Id))submitted.Add(model.Events[i].Id,i);
                model.Tasks = model.Tasks.OrderBy(t=>t.Created!="" ? t.Created : submitted.ContainsKey(t.Id) ? model.Events[submitted[t.Id]].Time : "9999", StringComparer.Ordinal)
                    .ThenBy(t=>submitted.ContainsKey(t.Id)?submitted[t.Id]:Int32.MaxValue).ToList();
            }
            return model;
        }

        private static void WriteAtomic(string name, byte[] bytes, string backup)
        {
            string tmp = name + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                if (backup == null) File.Move(tmp, name);
                else File.Replace(tmp, name, backup);
            }
            finally
            {
                try { File.Delete(tmp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        public void Save(Model model)
        {
            if (!loaded) Load();
            byte[] next = Utf8.GetBytes(json.Serialize(model));
            Decode(next); // Only commit a complete file the next launch can load.
            byte[] existing = ReadIfPresent(path);
            if (existing == null ? primary != null : primary == null || !existing.SequenceEqual(primary))
                throw new IOException("数据文件已被其他程序更改，已停止写入。请重新打开待办。");
            Directory.CreateDirectory(directory);
            // Daily snapshots from v1 remain readable, but new writes only rotate one last known good copy.
            if (primary != null && lastGood == primary && primary.SequenceEqual(next)) return;

            string backup = null;
            if (primary != null)
                backup = primary == lastGood ? path + ".bak" :
                    path + ".damaged";
            WriteAtomic(path, next, backup);
            primary = lastGood = next;
        }
    }
}
