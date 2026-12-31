using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using W=System.Windows;

namespace PinTask {
  public partial class Board {
    TextBox NBField(double font,double leading,bool title){
      var b=Field("",2);b.Padding=M(0);b.FontSize=font;b.Foreground=ink;
      b.BorderThickness=new Thickness(0);b.Background=Brushes.Transparent;
      b.AcceptsReturn=!title;b.AcceptsTab=false;b.VerticalContentAlignment=VerticalAlignment.Top;
      b.TextWrapping=TextWrapping.Wrap;b.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
      b.MinHeight=leading+4;b.MaxHeight=title?125:Double.PositiveInfinity;
      b.FontWeight=title?FontWeights.SemiBold:FontWeights.Normal;
      TextBlock.SetLineHeight(b,leading);TextBlock.SetLineStackingStrategy(b,LineStackingStrategy.BlockLineHeight);
      System.Windows.Automation.AutomationProperties.SetName(b,title?"笔记标题":"笔记正文");
      b.TextChanged+=delegate{NBEdited();};
      TextCompositionManager.AddPreviewTextInputStartHandler(b,delegate{NB.IME=true;});
      TextCompositionManager.AddPreviewTextInputHandler(b,delegate{NB.IME=false;});
      b.LostKeyboardFocus+=delegate{
        if(NB==null||NB.Closed)return;
        NB.IME=false;if(title&&NB.Dirty)NB.SaveTimer.Start();
      };
      return b;
    }
    Grid NBPaper(){
      var p=NB;var container=new Grid{Background=card,ClipToBounds=true};
      var max=p.Maximize=NBIcon(p.Win.WindowState==WindowState.Maximized?"copy":"square","最大化或还原",NBMax,muted,14,38);
      var min=NBIcon("minus","最小化 · 单击托盘图标恢复",delegate{p.Win.WindowState=WindowState.Minimized;},muted,15,38);
      var close=NBIcon("x","关闭  Ctrl + W",p.Win.Close,muted,16,38);
      var controls=H(min,max,close);controls.Margin=M(9,0,2);
      var actions=p.Actions=H();
      var header=Bar(Dock(controls,W.Controls.Dock.Right),Dock(actions,W.Controls.Dock.Right),new Grid());
      header.Height=54;header.Background=Brushes.Transparent;NBCaption(header);

      var title=p.Title=NBField(30,42,true);var body=p.Body=NBField(17,30,false);
      var state=p.SaveState=NBLine("",12,muted);
      var save=p.Save=Btn(state,delegate{NBSave(true);},"保存笔记  Ctrl + S",null,hover,6,26);
      save.Margin=M(10,0,0);save.Focusable=false;
      var meta=p.Meta=NBLine("",12.5,muted);
      var count=p.Count=NBLine("",12.5,muted);count.Margin=M(10,0,0);
      var details=new DockPanel{LastChildFill=false};
      details.Children.Add(Dock(save,W.Controls.Dock.Right));details.Children.Add(meta);details.Children.Add(count);
      details.Margin=M(2,0,0,6);details.Height=26;
      var titleBox=Prompt(title,"笔记标题",30);p.TitlePrompt=(TextBlock)titleBox.Children[1];
      var heading=V(details,titleBox);heading.Margin=M(0,12,0,20);
      p.Preview=V();p.Reader=NBScroll(p.Preview);
      var bodyGrid=new Grid();var input=Prompt(body,"",17);
      p.BodyPrompt=(TextBlock)input.Children[1];p.BodyPrompt.Margin=M(2,4,0,0);
      bodyGrid.Children.Add(input);bodyGrid.Children.Add(p.Reader);
      var tools=p.Tools=H();tools.Height=36;tools.Margin=M(-6,9,0,12);
      var editor=p.Editor=new Grid{MaxWidth=748,HorizontalAlignment=HorizontalAlignment.Stretch};
      editor.Children.Add(Bar(Dock(heading,W.Controls.Dock.Top),Dock(tools,W.Controls.Dock.Bottom),bodyGrid));
      body.SelectionChanged+=delegate{
        if(p.Changing||p.Closed||p.Body!=body)return;
        p.FormatSuppressed=false;NBRevealFormats();
      };
      var empty=V();var noNote=p.EmptyTitle=NBLine("",15,muted);noNote.Margin=M(0,0,0,12);noNote.HorizontalAlignment=HorizontalAlignment.Center;
      var label=p.EmptyLabel=NBLine("",13,accent,true);
      var start=p.EmptyAction=Btn(label,delegate{
        if(p.Search.Text.Trim()!=""){p.Search.Clear();p.Search.Focus();}
        else if(p.Filter=="trash"||p.Filter=="done"||p.Filter=="archive")NBRoute("");
        else NBNew();
      },null,soft,hover,14,32);
      start.HorizontalAlignment=HorizontalAlignment.Center;
      empty.Children.Add(noNote);empty.Children.Add(start);
      empty.HorizontalAlignment=HorizontalAlignment.Center;empty.VerticalAlignment=VerticalAlignment.Center;
      p.Blank=empty;
      var center=new Grid();center.Children.Add(empty);center.Children.Add(editor);
      container.Children.Add(Bar(Dock(header,W.Controls.Dock.Top),center));
      return container;
    }
    Border NBSep(){
      return new Border{Width=1,Height=15,Margin=M(6,0,6),Background=line,VerticalAlignment=VerticalAlignment.Center};
    }
    // Fit up to three title lines. Keep the body editable even with a very long title.
    void NBResizeTitle(double available){
      var p=NB;if(p.Title==null||p.TitlePrompt==null)return;
      var size=available<460?24:available<590?27:30;
      if(p.Title.FontSize==size&&p.Title.MaxHeight==3*(size+11)+4)return;
      var leading=size+11;
      p.Title.FontSize=p.TitlePrompt.FontSize=size;
      p.Title.MinHeight=leading+4;p.Title.MaxHeight=3*leading+4;
      TextBlock.SetLineHeight(p.Title,leading);
    }
    void NBRevealFormats(){
      var p=NB;if(p==null||p.Formats==null)return;
      bool show=p.FormatPinned||(p.Body.SelectionLength>0&&!p.FormatSuppressed);
      if(show==(p.Formats.Visibility==Visibility.Visible))return;
      p.Formats.Visibility=show?Visibility.Visible:Visibility.Collapsed;
      p.FormatToggle.Content=NBFormatLabel(show);
      Hint(p.FormatToggle,show?"收起排版工具":"展开排版工具，选中文字时也会自动展开");
      if(show)Arrive(p.Formats,4,155);
    }
    UIElement NBFormatLabel(bool open){
      if(open)return Glyph("chevron-left",16,accent);
      var icon=Glyph("align-left",16,muted);icon.Margin=M(0,0,7);
      return H(icon,NBLine("排版",13,muted));
    }
    void NBButtons(){
      var p=NB;var t=NBCurrent();bool editable=!p.Title.IsReadOnly;
      var actions=p.Actions.Children;actions.Clear();
      if(p.Editor.Visibility==Visibility.Visible)
        actions.Add(NBIcon(p.ReadOnlyMode?"pencil":"eye",p.ReadOnlyMode?"返回原文  Ctrl + P":"预览排版  Ctrl + P",NBPreview,p.ReadOnlyMode?accent:muted,17,34));
      if(t!=null&&!p.FocusMode){
        if(t.Deleted==""){
          actions.Add(NBIcon("star",t.Starred?"取消收藏  Ctrl + D":"收藏  Ctrl + D",NBStar,t.Starred?accent:muted,17,34));
        }
        actions.Add(NBIcon(Logic.Live(t)?"circle-check":"rotate-ccw",Logic.Live(t)?"标为完成  Ctrl + Enter":"恢复待办  Ctrl + Enter",
          delegate{NBChange(false);},t.Done!=""?green:muted,17,34));
        if(t.Deleted=="")actions.Add(NBIcon("trash-2","移到已删除",delegate{NBChange(true);},muted,16,34));
      }
      if(p.Editor.Visibility==Visibility.Visible||p.FocusMode){
        actions.Add(NBIcon(p.FocusMode?"minimize-2":"focus",p.FocusMode?"退出专注  F11":"专注模式  F11",NBFocus,p.FocusMode?accent:muted,17,34));
      }
      actions.Add(NBSep());
      p.Tools.Children.Clear();p.Formats=null;
      p.Tools.Visibility=editable&&!p.ReadOnlyMode?Visibility.Visible:Visibility.Collapsed;
      if(editable&&!p.ReadOnlyMode){
        var toggle=p.FormatToggle=Btn(NBFormatLabel(false),delegate{
          p.FormatPinned=p.Formats.Visibility!=Visibility.Visible;
          p.FormatSuppressed=!p.FormatPinned;NBRevealFormats();
        },"展开排版工具，选中文字时也会自动展开",null,hover,7,31);
        toggle.Focusable=false;
        var panel=p.Formats=H();panel.Visibility=Visibility.Collapsed;
        p.Tools.Children.Add(toggle);p.Tools.Children.Add(panel);
        var tools=panel.Children;
        Action<string,string,Action> add=(glyph,tip,action)=>tools.Add(NBIcon(glyph,tip,action,muted,16,29));
        add("heading-2","二级标题",delegate{NBFormat("## ");});
        add("bold","粗体  Ctrl + B",delegate{NBFormat("**");});
        add("italic","斜体  Ctrl + I",delegate{NBFormat("*");});
        tools.Add(NBSep());
        add("list","无序列表",delegate{NBFormat("- ");});
        add("list-ordered","有序列表",delegate{NBFormat("1. ");});
        add("list-checks","任务列表",delegate{NBFormat("- [ ] ");});
        add("hash","插入标签",delegate{NBFormat("#");});
        tools.Add(NBSep());
        add("undo-2","撤销  Ctrl + Z",delegate{var b=p.Title.IsKeyboardFocusWithin?p.Title:p.Body;b.Focus();b.Undo();});
        add("redo-2","重做  Ctrl + Y",delegate{var b=p.Title.IsKeyboardFocusWithin?p.Title:p.Body;b.Focus();b.Redo();});
        NBRevealFormats();
      }
    }
    void NBFormat(string mark){
      var p=NB;var b=p.Body;
      if(p.Editor.Visibility!=Visibility.Visible||p.ReadOnlyMode||b.IsReadOnly)return;
      b.Focus();
      int start=b.SelectionStart,len=b.SelectionLength;
      string selected=b.SelectedText;
      if(mark=="*"||mark=="**"){
        bool remove=start>=mark.Length&&start+len+mark.Length<=b.Text.Length&&
          b.Text.Substring(start-mark.Length,mark.Length)==mark&&b.Text.Substring(start+len,mark.Length)==mark;
        if(remove){b.Select(start-mark.Length,len+mark.Length*2);b.SelectedText=selected;b.Select(start-mark.Length,len);}
        else {b.SelectedText=mark+selected+mark;b.Select(start+mark.Length,len);}
      }else if(mark=="#"){
        var prefix=(start>0&&!Char.IsWhiteSpace(b.Text[start-1]))?" #":"#";
        b.SelectedText=prefix+selected;b.Select(start+prefix.Length,len);
      }else{
        int first=start==0?0:b.Text.LastIndexOf('\n',start-1)+1;
        int last=start+len;
        string raw=b.Text.Substring(first,last-first);
        var lines=raw.Split(new[]{'\n'});
        string[] prefix=lines.Select((s,i)=>mark=="1. "?(i+1)+". ":mark).ToArray();
        bool strip=lines.Select((s,i)=>s.StartsWith(prefix[i],StringComparison.Ordinal)).All(v=>v);
        var changed=String.Join("\n",lines.Select((s,i)=>strip?s.Substring(prefix[i].Length):prefix[i]+s));
        b.Select(first,last-first);b.SelectedText=changed;
        if(len==0)b.CaretIndex=first+changed.Length;else b.Select(first,changed.Length);
      }
    }
    static readonly Regex NBInline=new Regex(@"(\*\*[^*\n]+\*\*|\*[^*\n]+\*|#[\p{L}\p{N}_-]+)");
    void NBPreview(){
      var p=NB;if(p.Editor.Visibility!=Visibility.Visible)return;
      p.ReadOnlyMode=!p.ReadOnlyMode;
      if(p.ReadOnlyMode){
        p.Preview.Children.Clear();
        foreach(var source in Regex.Split(p.Body.Text,@"\r\n?|\n")){
          string text=source;
          int level=OriginalContent.Level(text);bool heading=level>0;
          if(heading)text=text.TrimStart().Substring(level).TrimStart();
          else if(text.StartsWith("- [ ] "))text="☐  "+text.Substring(6);
          else if(text.StartsWith("- [x] ")||text.StartsWith("- [X] "))text="☑  "+text.Substring(6);
          else if(text.StartsWith("- "))text="•   "+text.Substring(2);
          var row=Txt("",heading?Math.Max(17,level==1?26:26-2*level):17,ink,heading);
          row.LineHeight=heading?row.FontSize+14:30;row.MinHeight=text==""?17:row.LineHeight;row.TextWrapping=TextWrapping.Wrap;
          if(heading)row.Margin=M(0,7,0,6);
          foreach(string part in NBInline.Split(text)){
            var run=new Run(part);
            if(part.StartsWith("**")&&part.Length>4&&part.EndsWith("**")){run.Text=part.Substring(2,part.Length-4);run.FontWeight=FontWeights.Bold;}
            else if(part.StartsWith("*")&&part.Length>2&&part.EndsWith("*")){run.Text=part.Substring(1,part.Length-2);run.FontStyle=FontStyles.Italic;}
            else if(part.StartsWith("#"))run.Foreground=accent;
            row.Inlines.Add(run);
          }
          p.Preview.Children.Add(row);
        }
        if(String.IsNullOrWhiteSpace(p.Body.Text)){
          p.Preview.Children.Clear();p.Preview.Children.Add(Txt("这篇笔记只有标题",15,muted));
        }
        p.Reader.ScrollToTop();
      }
      ((FrameworkElement)p.Body.Parent).Visibility=p.ReadOnlyMode?Visibility.Collapsed:Visibility.Visible;
      p.Reader.Visibility=p.ReadOnlyMode?Visibility.Visible:Visibility.Collapsed;
      if(!p.ReadOnlyMode)p.Body.Focus();
      NBMeta();NBButtons();Arrive(p.ReadOnlyMode?(UIElement)p.Reader:p.Body,4,175);
    }
  }
}
