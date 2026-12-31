using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using W=System.Windows;

namespace PinTask {
  public partial class Board {
    // Reveal controls in a separate strip. A row's available width never changes on hover.
    Border toolsStrip;
    DispatcherTimer toolsExit;
    bool keyboardNav, toolsOpen, movingBoard;
    void SetupBoardTools(){
      toolsExit=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(240)};
      toolsExit.Tick+=delegate{
        toolsExit.Stop();
        if(!IsMouseOver&&!movingBoard&&!SizingBoard&&dragRow==null&&menuRow==null&&!KeyboardInBoard())ShowBoardTools(false);
      };
      MouseEnter+=delegate{toolsExit.Stop();};
      MouseLeave+=delegate{if(!movingBoard&&!SizingBoard)toolsExit.Start();};
      PreviewKeyDown+=(sender,e)=>{
        if(SizingBoard)return;
        if(e.Key==Key.Tab||e.Key==Key.F6){
          keyboardNav=true;ShowBoardTools(true);
          if(e.Key==Key.F6&&toolsStrip!=null&&toolsStrip.IsVisible){
            toolsStrip.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));e.Handled=true;
          }
        }
        if(e.Key==Key.Escape&&panel==null&&dragRow==null&&!rightHeld){keyboardNav=false;ShowBoardTools(false);}
      };
      PreviewMouseDown+=delegate{keyboardNav=false;};
      Deactivated+=delegate{keyboardNav=false;toolsExit.Start();};
      IsVisibleChanged+=delegate{if(!IsVisible)ShowBoardTools(false);};
    }
    bool KeyboardInBoard(){return keyboardNav&&IsKeyboardFocusWithin;}
    void StopBoardTools(){if(toolsExit!=null)toolsExit.Stop();}
    void ShowBoardTools(bool show){
      if(toolsStrip==null||SizingBoard)return;
      show=(show||taskRows.Count==0)&&!Look.PassClicks;
      var bar=toolsStrip;
      if(toolsOpen==show)return;
      toolsOpen=show;bar.IsHitTestVisible=show;
      if(show)bar.Visibility=Visibility.Visible;
      double target=show?1:0,current=bar.Opacity;
      bar.BeginAnimation(OpacityProperty,null);bar.Opacity=target;
      if(!MotionOK||testing||!IsVisible||Math.Abs(current-target)<.01){
        bar.Visibility=show?Visibility.Visible:Visibility.Collapsed;
        ((TranslateTransform)bar.RenderTransform).Y=0;
        return;
      }
      int duration=show?Theme.RevealMs:Theme.HideMs;
      var fade=new DoubleAnimation(current,target,TimeSpan.FromMilliseconds(duration)){
        EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
      fade.Completed+=delegate{if(bar==toolsStrip&&!toolsOpen)bar.Visibility=Visibility.Collapsed;};
      bar.BeginAnimation(OpacityProperty,fade);
      var tr=(TranslateTransform)bar.RenderTransform;
      if(show&&current==0)tr.Y=-4;
      Animate(tr,TranslateTransform.YProperty,show?0:-4,duration);
    }
    Button TextTool(string icon,string label,string hint,Action action,bool primary=false){
      var fg=primary?accent:muted;
      var symbol=Glyph(icon,primary?17:16,fg);
      var text=Txt(label,13,fg,primary);text.Margin=M(6);
      return Btn(H(symbol,text),action,hint,null,primary?soft:hover,8,30);
    }
    Border BoardTools(){
      var plus=TextTool("plus","新增","新增待办  Ctrl + N",delegate{Edit(null);},true);
      var notebook=TextTool("notebook-pen","笔记","打开笔记  Ctrl + B",Notebook);
      var history=TextTool("history","历史","历史记录  Ctrl + H",History);
      var pass=Btn(Glyph("mouse-pointer-2",16),TogglePass,"开启鼠标穿透",null,null,8,30);
      pass.ToolTipOpening+=delegate{pass.ToolTip="开启鼠标穿透 · "+PassHint();};
      var gear=Btn(Glyph("settings-2",17),Settings,"设置与提醒方式  Ctrl + ,",null,null,8,30);
      var sep=new Border{Height=14,Width=1,Background=line,Margin=M(6,0,6)};
      var bar=Bar(Dock(plus,W.Controls.Dock.Left),Dock(H(notebook,history,sep,pass,gear),W.Controls.Dock.Right));
      bar.LastChildFill=false;
      bar.Margin=M(7,5,7,7);
      Action adapt=delegate{
        var labels=(bar.ActualWidth>0?bar.ActualWidth+34:Width/Look.BoardScale)>=352?Visibility.Visible:Visibility.Collapsed;
        foreach(var b in new[]{notebook,history})((StackPanel)b.Content).Children[1].Visibility=labels;
        sep.Margin=labels==Visibility.Visible?M(6,0,6):M(2,0,2);
      };
      adapt();bar.SizeChanged+=delegate{adapt();};
      var boundary=Line();boundary.Margin=M(14,0,14);
      toolsOpen=!Look.PassClicks&&(taskRows.Count==0||IsMouseOver||KeyboardInBoard());
      toolsStrip=new Border{Child=V(boundary,bar),CornerRadius=new CornerRadius(0,0,10,10),
        Height=Theme.ToolsHeight,Background=paper,ClipToBounds=true,RenderTransform=new TranslateTransform(),
        Visibility=toolsOpen?Visibility.Visible:Visibility.Collapsed,Opacity=toolsOpen?1:0,IsHitTestVisible=toolsOpen};
      return toolsStrip;
    }
  }
}
