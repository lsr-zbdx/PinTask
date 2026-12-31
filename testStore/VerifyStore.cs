using System;
using System.IO;
using System.Text;
using System.Linq;
using PinTask;

class VerifyStore
{
    static int assertions;
    static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception(name);
        Console.WriteLine("PASS " + name);
        assertions++;
    }
    static void Reject(Action action, string name)
    {
        try { action(); }
        catch (InvalidDataException) { Check(true, name); return; }
        catch (IOException) { Check(true, name); return; }
        throw new Exception(name);
    }
    public static void Main()
    {
        string root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Guid.NewGuid().ToString("N"));
        string primary = Path.Combine(root, "tasks.json");
        string backups = Path.Combine(root, "backups");
        Store store = new Store(root);
        Model m = store.Load();
        Check(!Directory.Exists(root) && m.Tasks.Count == 0 && m.Events.Count == 0 &&
            m.AutoWidth && m.Width == 340 && m.Opacity == 0.92 && m.Pinned, "initial defaults, read-only load");
        m.Tasks.Add(new Todo { Id = "1", Text = "备忘 👋", Note = "正文行一\n行二", Done = "2026-12-29", Archived = "2026-12-29",
            Created = "2026-12-29 01:02:03", Notified = "2026-12-29 01:03:45" });
        m.Events.Add(new Entry { Id = "1", Time = "2026-12-29", Action = "完成", Text = m.Tasks[0].Text });
        m.Left = -1440.5;
        m.Top = 144.87;
        m.Positioned = true;
        m.Dark = true;
        m.AutoWidth = false;
        store.Save(m);
        string first = File.ReadAllText(primary);
        Check(first.Contains("备忘 👋"), "UTF-8");
        File.SetAttributes(primary, FileAttributes.ReadOnly);
        Model read = new Store(root).Load();
        File.SetAttributes(primary, FileAttributes.Normal);
        Check(read.Tasks[0].Note == m.Tasks[0].Note && read.Tasks[0].Text == m.Tasks[0].Text &&
            read.Left == m.Left && read.Top == m.Top && read.Dark && !read.AutoWidth && read.Positioned &&
            read.Events.Count == 1 && read.Events[0].Time == "2026-12-29" && read.Tasks[0].Archived == m.Tasks[0].Archived,
            "read-only file, dates, event and geometry round trip");
        m.Tasks[0].Text = "更新一";
        store.Save(m);
        Check(File.ReadAllText(primary + ".bak") == first, "previous file backup");
        m.Tasks[0].Text = "更新二";
        store.Save(m);
        Check(!Directory.Exists(backups)&&File.ReadAllText(primary + ".bak").Contains("更新一"), "single rotating last-good copy only");
        string good = File.ReadAllText(primary);
        m.BottomTaskId = "unknown";
        Reject(() => store.Save(m), "unknown bottom task ID");
        m.BottomTaskId = "";
        m.Tasks[0].Done = "2026-02-29";
        Reject(() => store.Save(m), "invalid date");
        m.Tasks[0].Done = "";
        m.Tasks.Add(new Todo { Id = "1", Text = "duplicate" });
        Reject(() => store.Save(m), "duplicate ID");
        m.Tasks.RemoveAt(1);
        m.Events[0].Note = null;
        Reject(() => store.Save(m), "null field");
        Check(File.ReadAllText(primary) == good, "invalid writes left disk intact");
        m.Events[0].Note = "";
        File.WriteAllText(primary, "{}");
        Reject(() => store.Save(m), "out-of-band write");
        Model fallback = store.Load();
        Check(store.Warning != "" && fallback.Tasks[0].Text == "更新一" && File.ReadAllText(primary) == "{}", "backup fallback without writing");
        store.Save(fallback);
        Check(File.ReadAllText(Directory.GetFiles(root, "*.damaged").Single()) == "{}", "damaged file retained");
        Check(File.ReadAllText(primary + ".bak").Contains("更新一") && new Store(root).Load().Tasks.Count == 1, "last healthy backup preserved");
        Directory.CreateDirectory(backups); File.WriteAllText(Path.Combine(backups,"tasks-2000-01-01.json"),first);File.WriteAllText(primary, "{bad");
        File.WriteAllText(primary + ".bak", first.Replace("\"Text\":\"备忘 👋\"", "\"Text\":42"));
        Check(store.Load().Tasks[0].Text == "备忘 👋" && store.Warning.Contains("tasks-"), "reject bad field type, recover daily copy");
        string previous = Path.Combine(backups, "tasks-2000-01-01.json");

        store.Save(fallback);
        Check(Directory.GetFiles(backups).Length == 1 && File.ReadAllText(previous) == first, "older days retained");
        File.Delete(primary);
        Check(store.Load().Tasks[0].Id == "1" && store.Warning != "", "missing primary recovery");
        foreach (string f in Directory.GetFiles(backups)) File.WriteAllText(f, "null");
        Reject(() => store.Load(), "all damaged, refuse empty fallback");
        Reject(() => store.Save(new Model()), "all damaged, refuse overwrite");
        Check(!File.Exists(primary), "no empty model persisted");
        Check(Directory.GetFiles(root, "*.tmp", SearchOption.AllDirectories).Length == 0, "no orphaned temporaries");
        Console.WriteLine("PASS " + assertions + " checks");
    }
}
