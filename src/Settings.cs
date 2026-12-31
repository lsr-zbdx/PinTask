using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Shapes;
using System.Globalization;
using W=System.Windows;
namespace PinTask {
  public partial class Board {
    CheckBox Check(string label,bool state){
      var choice=new CheckBox{Content=Txt(label,13,ink),IsChecked=state,Cursor=Cursors.Hand};
      Hint(choice,label);
      string template=@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='CheckBox'>
        <DockPanel Background='Transparent'><Border x:Name='box' Margin='0,3,10,0' Width='17' Height='17' VerticalAlignment='Top' Background='{CARD}' CornerRadius='5' BorderThickness='1' BorderBrush='{RULE}'>
          <Path x:Name='icon' Stroke='{PAPER}' StrokeThickness='1.8' StrokeLineJoin='Round' StrokeStartLineCap='Round' StrokeEndLineCap='Round' HorizontalAlignment='Center' VerticalAlignment='Center' Data='M0,4 L3,7 9,0' Visibility='Hidden'/>
        </Border><ContentPresenter /></DockPanel>
        <ControlTemplate.Triggers><Trigger Property='IsChecked' Value='True'><Setter TargetName='box' Property='Background' Value='{ACCENT}'/><Setter TargetName='box' Property='BorderBrush' Value='{ACCENT}'/><Setter TargetName='icon' Property='Visibility' Value='Visible'/></Trigger></ControlTemplate.Triggers></ControlTemplate>";
      choice.Template=TemplateFor(template);return choice;
    }
    ControlTemplate TemplateFor(string text){
      return (ControlTemplate)XamlReader.Parse(text.Replace("{CARD}",card.ToString()).Replace("{RULE}",line.ToString()).Replace("{PAPER}",paper.ToString()).Replace("{ACCENT}",accent.ToString()));
    }
    Slider Precision(double min,double max,double value,string name){
      var slider=new Slider{Minimum=min,Maximum=max,Value=value,IsSnapToTickEnabled=true,TickFrequency=1,SmallChange=1,LargeChange=10,Height=27,IsMoveToPointEnabled=true,Cursor=Cursors.Hand};
      string template=@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Slider'>
        <Grid Background='Transparent'><Border Margin='7,0,7,0' Height='4' CornerRadius='2' Background='{RULE}'/>
        <Track x:Name='PART_Track'>
          <Track.DecreaseRepeatButton><RepeatButton Command='Slider.DecreaseLarge'>
            <RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'><Border CornerRadius='2' Background='{ACCENT}' Height='4' Margin='5,0,-5,0'/></Border></ControlTemplate></RepeatButton.Template>
          </RepeatButton></Track.DecreaseRepeatButton>
          <Track.IncreaseRepeatButton><RepeatButton Command='Slider.IncreaseLarge'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.IncreaseRepeatButton>
          <Track.Thumb><Thumb Width='18' Height='18' Cursor='Hand'><Thumb.Template><ControlTemplate TargetType='Thumb'><Ellipse Fill='{CARD}' Stroke='{ACCENT}' StrokeThickness='3'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
        </Track></Grid></ControlTemplate>";
      slider.Template=TemplateFor(template);Hint(slider,name+"，方向键微调");return slider;
    }
    Button ToggleRow(string label,bool initial,Action<bool> update,out Action<bool> reflect){
      var offset=new TranslateTransform(initial?16:0,0);
      var dot=new Ellipse{Width=15,Height=15,Fill=Brushes.White,HorizontalAlignment=HorizontalAlignment.Left,RenderTransform=offset};
      var idle=Look.Dark?B("555A65"):B("ADB1BA");var tint=new SolidColorBrush(((SolidColorBrush)(initial?accent:idle)).Color);
      var track=new Border{Width=37,Height=21,Background=tint,CornerRadius=new CornerRadius(11),Child=dot,Padding=new Thickness(3)};
      var inner=Bar(Dock(track,W.Controls.Dock.Right),Txt(label,14,ink));
      var toggle=Btn(inner,null,label,null,hover,8,38);toggle.HorizontalContentAlignment=HorizontalAlignment.Stretch;
      toggle.Margin=M(-7,0,-7);
      bool on=initial;Action<bool> set=v=>{on=v;Tint(tint,v?accent:idle,170);Animate(offset,TranslateTransform.XProperty,v?16:0,175);Hint(toggle,label+(v?"，已开启":"，已关闭"));};
      reflect=set;toggle.Click+=delegate{set(!on);update(on);};
      Hint(toggle,label+(on?"，已开启":"，已关闭"));return toggle;
    }
    Button FitChoice(string title,bool initial,Action<bool> update,out Action<bool> reflect){
      var tick=Glyph("check",11,accent);tick.Margin=M(0,0,2);
      var label=Txt("自动",12);
      var border=new Border{CornerRadius=new CornerRadius(5),BorderThickness=new Thickness(1),
        Child=H(tick,label),Width=48,Height=23,VerticalAlignment=VerticalAlignment.Center};
      border.Child.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
      var button=Btn(border,null,null,null,hover,0,23);
      bool on=initial;
      Action<bool> set=v=>{
        on=v;tick.Visibility=v?Visibility.Visible:Visibility.Collapsed;
        border.Background=v?soft:Brushes.Transparent;border.BorderBrush=v?soft:line;
        label.Foreground=v?accent:muted;
        Hint(button,title+"跟随内容，"+(v?"已开启":"已关闭"));
      };
      reflect=set;set(on);
      button.Click+=delegate{set(!on);update(on);};
      return button;
    }
    FrameworkElement Meter(string title,string unit,Slider slider,Button mode=null){
      var caption=H(Txt(title,14));caption.Width=114;
      if(mode!=null){mode.Margin=M(7);caption.Children.Add(mode);}
      var value=Field("");value.Width=42;value.MinHeight=0;value.Height=26;value.MaxLength=5;
      value.Padding=M(0);value.FontFamily=Theme.Mono;value.TextAlignment=TextAlignment.Right;
      value.Background=Brushes.Transparent;value.BorderThickness=M(0);
      Hint(value,title+"，可直接输入数值");
      value.ToolTipOpening+=delegate{value.ToolTip=title+"，可直接输入 "+slider.Minimum+" – "+slider.Maximum;};
      var suffix=Txt(unit.Trim(),12,muted);suffix.Margin=M(3,0,5);suffix.MinWidth=14;
      var minus=Btn(Glyph("minus",12),delegate{slider.Value-=1;},title+"减少 1",null,line,6,25);
      var plus=Btn(Glyph("plus",12),delegate{slider.Value+=1;},title+"增加 1",null,line,6,25);
      var stepper=new Border{Background=hover,CornerRadius=new CornerRadius(7),Child=H(minus,value,suffix,plus),
        BorderBrush=Brushes.Transparent,BorderThickness=new Thickness(1),Padding=new Thickness(1),VerticalAlignment=VerticalAlignment.Center};
      bool updating=false;
      Action read=delegate{
        minus.IsEnabled=slider.Value>slider.Minimum;plus.IsEnabled=slider.Value<slider.Maximum;
        if(updating)return;
        updating=true;value.Text=Math.Round(slider.Value).ToString(CultureInfo.InvariantCulture);updating=false;
      };
      read();slider.ValueChanged+=delegate{read();};
      // Minimum depends on zoom. A new limit need not change Value.
      slider.Tag=read;
      value.GotKeyboardFocus+=delegate{value.SelectAll();stepper.BorderBrush=accent;};
      value.PreviewMouseLeftButtonDown+=(o,e)=>{if(!value.IsKeyboardFocusWithin){value.Focus();e.Handled=true;}};
      InputMethod.SetIsInputMethodEnabled(value,false);
      value.PreviewTextInput+=(o,e)=>{foreach(char c in e.Text)if(c<'0'||c>'9'){e.Handled=true;break;}};
      value.TextChanged+=delegate{
        if(updating)return;
        int n;
        if(!Int32.TryParse(value.Text,out n)||n<slider.Minimum||n>slider.Maximum){
          stepper.BorderBrush=value.Text.Length<3?accent:danger;return;
        }
        stepper.BorderBrush=accent;updating=true;slider.Value=n;updating=false;
      };
      Action commitNumber=delegate{
        int n;
        if(Int32.TryParse(value.Text,out n))slider.Value=Math.Max(slider.Minimum,Math.Min(n,slider.Maximum));
        read();
      };
      value.LostKeyboardFocus+=delegate{commitNumber();stepper.BorderBrush=Brushes.Transparent;};
      value.PreviewKeyDown+=(o,e)=>{
        if(e.Key==Key.Enter){commitNumber();slider.Focus();e.Handled=true;}
        else if(e.Key==Key.Up||e.Key==Key.Down){slider.Value+=e.Key==Key.Up?1:-1;value.SelectAll();e.Handled=true;}
      };
      slider.Margin=M(3,0,14);
      var row=Bar(Dock(caption,W.Controls.Dock.Left),Dock(stepper,W.Controls.Dock.Right),slider);
      row.Height=38;row.Margin=M(1,0,1);return row;
    }
    // A miniature of the list gives each appearance a recognisable surface even before switching.
    Button SettingsAppearance(bool night,bool current,Action choose){
      var sampleInk=night?B("D7D9E2"):B("52565E");
      var swatch=V();swatch.VerticalAlignment=VerticalAlignment.Center;
      foreach(int size in new[]{33,22,28}){
        var mark=new Border{Background=sampleInk,Opacity=.48,Width=3,Height=3,CornerRadius=new CornerRadius(2)};
        var stroke=new Border{Background=sampleInk,Opacity=.88,Width=size,Height=2,Margin=M(4,0),CornerRadius=new CornerRadius(1)};
        var row=H(mark,stroke);row.Height=8;swatch.Children.Add(row);
      }
      var sheet=new Border{Width=60,Height=39,CornerRadius=new CornerRadius(6),Background=night?B("25262B"):Brushes.White,
        Padding=M(9,0),BorderThickness=new Thickness(1),BorderBrush=night?B("494B52"):B("DADCE2"),Child=swatch,Margin=M(0,0,13)};
      var choice=Txt(night?"深色":"浅色",14,ink,current);
      var selected=new Border{Width=17,Height=17,CornerRadius=new CornerRadius(9),Background=accent,
        VerticalAlignment=VerticalAlignment.Center,Child=Glyph("check",12,paper),Visibility=current?Visibility.Visible:Visibility.Hidden};
      var contents=Bar(Dock(sheet,W.Controls.Dock.Left),Dock(selected,W.Controls.Dock.Right),choice);
      var outline=new Border{CornerRadius=new CornerRadius(8),BorderThickness=new Thickness(1),
        BorderBrush=current?accent:line,Padding=M(12,0,13),Height=61,Child=contents};
      var button=Btn(outline,choose,night?"使用深色":"使用浅色",current?soft:card,current?soft:hover,0,61);
      button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
      return button;
    }
    FrameworkElement SettingsDivider(string title){
      var caption=Txt(title,12.5,muted,true);caption.Margin=M(1,0,13);
      var rule=Line();rule.VerticalAlignment=VerticalAlignment.Center;
      var row=Bar(Dock(caption,W.Controls.Dock.Left),rule);row.Margin=M(0,12,0,4);return row;
    }
    Button SettingsLink(string icon,string label,string help,Func<string> summary,Action action){
      var status=Txt(summary(),12.5,muted);status.Margin=M(0,0,8);
      var glyph=Glyph(icon,16,muted);glyph.Margin=M(0,0,10);
      var row=Bar(Dock(glyph,W.Controls.Dock.Left),Dock(H(status,Glyph("chevron-right",15)),W.Controls.Dock.Right),Txt(label,14));
      var button=Btn(row,delegate{action();status.Text=summary();},help,null,hover,8,38);
      button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.Margin=M(-7,0,-7);return button;
    }
    string RecognitionSummary(){
      if(providers.Faulted)return "配置异常";
      if(providers.Enabled&&providers.Origin(providers.Active)!="")return providers.Active.Name+" · 自动识别";
      return providers.OfflineEnabled?"本机识别简单时间":"自动识别已关闭";
    }
    void Settings(){
      preview=Logic.Copy(m);
      bool starting=!testing&&App.AutoStart(),autoRun=starting,confirmed=false;
      double savedLeft=Left,savedTop=Top;var area=WorkArea();
      var page=V();var w=Dialog("设置",502,page);
      bool right=Left+Width*.5>=area.Left+area.Width*.5;
      double fixedEdge=right?Left+Width:Left;
      double available=right?fixedEdge-area.Left:area.Right-fixedEdge;
      double reserve=Math.Max(Width,Math.Min(720,available-w.Width-10));
      w.Left=right?Math.Max(area.Left,fixedEdge-reserve-w.Width):Math.Min(area.Right-w.Width,fixedEdge+reserve);
      w.Top=Math.Max(area.Top,Math.Min(Top,area.Bottom-702));
      Action<bool> resize=rebuild=>{
        if(preview==null||!IsLoaded)return;
        if(rebuild)Refresh();else PreviewBoardSize();
        Left=right?fixedEdge-Width:fixedEdge;Top=savedTop;Fit(true);
      };
      Action syncAutoHeight=null;
      SizeChangedEventHandler followHeight=(o,e)=>{if(e.HeightChanged&&syncAutoHeight!=null)syncAutoHeight();};
      SizeChanged+=followHeight;
      Action populate=null;
      populate=delegate{
        var p=preview;
        var modes=new UniformGrid{Rows=1,Columns=2,Margin=M(0,0,0,3)};
        for(int n=0;n<2;n++){
          bool night=n==1;
          var choice=SettingsAppearance(night,night==p.Dark,delegate{
            if(night==p.Dark)return;
            p.Dark=night;RenderOptions();resize(true);
            page=V();Dress(w,page);populate();Arrive(page,3,180);
          });
          choice.Margin=night?M(5,0):M(0,0,5);
          modes.Children.Add(choice);
        }
        Action<bool> reflectPin,reflectAuto,reflectWidth,reflectHeight;
        var pin=ToggleRow("始终置顶",p.Pinned,v=>{p.Pinned=v;Topmost=v;w.Topmost=v;},out reflectPin);
        var start=ToggleRow("开机自启动",autoRun,v=>{autoRun=v;},out reflectAuto);
        double maxWidth=Math.Floor(MaxBoardWidth(area)),maxHeight=Math.Floor(area.Height);
        Func<double> visibleHeight=()=>ActualHeight>0?ActualHeight:BaseHeight*p.BoardScale;
        var zoom=Precision(MinZoom*100,MaxZoom*100,Math.Round(p.BoardScale*100),"整体缩放");
        var wide=Precision(Math.Ceiling(BaseWidth*p.BoardScale),maxWidth,Math.Round(p.AutoWidth?Width:p.Width),"窗口宽度");
        var tall=Precision(Math.Ceiling(BaseHeight*p.BoardScale),maxHeight,Math.Round(p.BoardHeight==0?visibleHeight():p.BoardHeight),"窗口高度");
        // Preserve unrounded dimensions across many small zoom steps, even at a screen edge.
        double naturalW=p.Width/p.BoardScale,naturalH=p.BoardHeight/p.BoardScale;
        bool sync=false;
        syncAutoHeight=delegate{
          if(sync||p.BoardHeight!=0)return;
          sync=true;tall.Value=Math.Round(visibleHeight());sync=false;
        };
        Action<bool> syncSize=rebuild=>{
          sync=true;
          try{
            resize(rebuild);
            wide.Minimum=Math.Ceiling(BaseWidth*p.BoardScale);
            tall.Minimum=Math.Ceiling(BaseHeight*p.BoardScale);
            wide.Value=Math.Round(p.AutoWidth?Width:p.Width);
            tall.Value=Math.Round(p.BoardHeight==0?visibleHeight():p.BoardHeight);
          }finally{sync=false;}
        };
        var fitWidth=FitChoice("宽度",p.AutoWidth,v=>{
          if(!v){p.Width=Width;naturalW=p.Width/p.BoardScale;}
          p.AutoWidth=v;syncSize(false);
        },out reflectWidth);
        var fitHeight=FitChoice("高度",p.BoardHeight==0,v=>{
          p.BoardHeight=v?0:visibleHeight();
          naturalH=p.BoardHeight/p.BoardScale;
          syncSize(false);
        },out reflectHeight);
        zoom.ValueChanged+=delegate{
          p.BoardScale=Math.Round(zoom.Value)/100;
          if(!p.AutoWidth)p.Width=Math.Min(maxWidth,naturalW*p.BoardScale);
          if(p.BoardHeight>0)p.BoardHeight=Math.Min(maxHeight,naturalH*p.BoardScale);
          syncSize(false);
          ((Action)wide.Tag)();((Action)tall.Tag)();
        };
        wide.ValueChanged+=delegate{
          if(sync)return;
          if(p.AutoWidth){p.AutoWidth=false;reflectWidth(false);}
          p.Width=Math.Round(wide.Value);naturalW=p.Width/p.BoardScale;syncSize(false);
        };
        tall.ValueChanged+=delegate{
          if(sync)return;
          if(p.BoardHeight==0)reflectHeight(false);
          p.BoardHeight=Math.Round(tall.Value);naturalH=p.BoardHeight/p.BoardScale;syncSize(false);
        };
        var op=Precision(0,100,Math.Round(p.Opacity*100),"背景不透明度");
        op.ValueChanged+=delegate{
          p.Opacity=Math.Round(op.Value)/100;
          UpdateOverlay();
        };
        Action<bool> reflectInk,reflectPass;
        var inkMode=ToggleRow("透明时自动调整字色",p.AdaptiveInk,v=>{p.AdaptiveInk=v;UpdateOverlay();},out reflectInk);
        inkMode.ToolTip="背景不透明度低于 85% 时，按每行背景调整字色。仅在本机取色。";
        var pass=ToggleRow("鼠标穿透",p.PassClicks,v=>{
          p.PassClicks=v;syncSize(true);
        },out reflectPass);
        pass.ToolTip="开启后点击会穿过浮窗。"+PassHint();
        var recovery=H();
        if(hotkey||testing){
          var chord=Txt("Ctrl + Alt + T",12,muted);chord.FontFamily=Theme.Mono;
          var keycap=new Border{CornerRadius=new CornerRadius(4),BorderThickness=new Thickness(1),BorderBrush=line,
            Background=card,Child=chord,Padding=M(6,2,6,2),Margin=M(0,0,6)};
          recovery.Children.Add(keycap);recovery.Children.Add(Txt("或单击托盘图标恢复点击",12,muted));
        }else recovery.Children.Add(Txt(PassHint(),12,muted));
        recovery.Margin=M(1,-1,0,4);
        var zoomrow=Meter("整体缩放","%",zoom);
        var widthrow=Meter("窗口宽度","px",wide,fitWidth);
        var heightrow=Meter("窗口高度","px",tall,fitHeight);
        var opacityrow=Meter("背景不透明度","%",op);
        var divider=Line();divider.Margin=M(0,11,0,9);
        var api=SettingsLink("sparkles","AI 服务与识别","设置本机识别、AI 服务与连接测试",RecognitionSummary,delegate{ApiSettings(w);});
        var remind=SettingsLink("bell","提醒方式","设置和测试静音提醒",ReminderSummary,delegate{ReminderSettings(w);});
        var save=ActionKey("确定",delegate{
          try{if(!testing&&autoRun!=starting)App.AutoStart(autoRun);}catch(Exception ex){MessageBox.Show(w,"无法更改自启动设置。\n"+ex.Message);return;}
          if(!Commit(delegate{
            m.Pinned=p.Pinned;m.Dark=p.Dark;m.AutoWidth=p.AutoWidth;m.Opacity=p.Opacity;m.Width=p.Width;
            m.BoardScale=p.BoardScale;m.BoardHeight=p.BoardHeight;
            m.AdaptiveInk=p.AdaptiveInk;m.PassClicks=p.PassClicks;
            m.Left=Left;m.Top=Top;m.Positioned=true;
          })){
            if(!testing&&autoRun!=starting)App.AutoStart(starting);return;
          }
          confirmed=true;w.Close();
        });
        var cancel=Link("取消",w.Close);cancel.Margin=M(0,0,8);
        var hide=Link("隐藏",delegate{w.Close();Hide();});Hint(hide,"隐藏到系统托盘");
        var quit=Link("退出",delegate{w.Close();Dispatcher.BeginInvoke(new Action(Quit));});Hint(quit,"退出轻记待办");
        var footer=Bar(Dock(save,W.Controls.Dock.Right),Dock(cancel,W.Controls.Dock.Right),H(hide,quit));footer.Margin=M(0,14);
        var split=Line();split.Margin=M(0,9,0,0);
        var pair=new UniformGrid{Rows=1,Columns=2};pin.Margin=M(-7,0,12);start.Margin=M(12,0,-7);
        pair.Children.Add(pin);pair.Children.Add(start);
        var sections=V(modes,SettingsDivider("尺寸与显示"),zoomrow,widthrow,heightrow,opacityrow,inkMode,
          SettingsDivider("窗口行为"),pair,pass,recovery,divider,remind,api);
        // Keep the actions reachable on short or high-DPI work areas.
        if(area.Height<718){
          var settingsScroll=NBScroll(sections);settingsScroll.MaxHeight=Math.Max(130,area.Height-212);
          sections.Margin=M(0,0,6);page.Children.Add(settingsScroll);
        }else page.Children.Add(sections);
        page.Children.Add(split);page.Children.Add(footer);
      };
      try{populate();Display(w);}finally{
        SizeChanged-=followHeight;preview=null;
        if(!confirmed){Left=savedLeft;Top=savedTop;}
        RenderOptions();
        if(IsLoaded){ApplyPass();Refresh();if(!confirmed){Left=savedLeft;Top=savedTop;Fit(true);}}
      }
    }
  }
}
