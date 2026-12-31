using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace PinTask {
  // Stable typography, ink on filled controls, icon aliases for the original editor.
  static class Theme {
    public const double Radius=7,BoardText=15.5,LineHeight=24,RowHeight=40,ToolsHeight=44;
    public const int RevealMs=155,HideMs=130,SettleMs=205;
    public static readonly FontFamily UI=new FontFamily("Inter, Segoe UI, Microsoft YaHei UI, Microsoft YaHei");
    public static readonly FontFamily Mono=new FontFamily("JetBrains Mono, Consolas, Microsoft YaHei UI");
    public static readonly SolidColorBrush Primary=ColorBrush(68,91,154),Pressed=ColorBrush(50,69,124);
    static SolidColorBrush ColorBrush(byte r,byte g,byte b){var b1=new SolidColorBrush(Color.FromRgb(r,g,b));b1.Freeze();return b1;}
    public static readonly Dictionary<string,string> Symbols=new Dictionary<string,string>{
      {"\uE711","x"},{"\uE787","calendar"},{"\uE823","clock-3"},{"\uE945","sparkles"},{"\uE76B","chevron-left"},
      {"\uE76C","chevron-right"},{"\uE721","search"},{"\uE70D","chevron-down"},{"\uE738","minus"},{"\uE710","plus"},
      {"\uE708","moon"},{"\uE706","sun"},{"\uE70F","pencil"},{"\uE895","loader-circle"},{"\uE73E","check"},
      {"\uE783","circle-alert"},{"\uE81C","history"},{"\uE713","settings"},{"\uE712","ellipsis"}
    };
  }
  public partial class Board {
    Style focusRing;
    Style KeyboardRing(){
      if(focusRing!=null)return focusRing;
      var edge=new FrameworkElementFactory(typeof(Border));
      edge.SetValue(Border.IsHitTestVisibleProperty,false);edge.SetValue(Border.CornerRadiusProperty,new CornerRadius(Theme.Radius));
      edge.SetValue(Border.BorderBrushProperty,accent);edge.SetValue(Border.BorderThicknessProperty,new Thickness(1.5));
      edge.SetValue(Border.OpacityProperty,.86);edge.SetValue(Border.MarginProperty,new Thickness(-1));
      var template=new ControlTemplate(typeof(Control)){VisualTree=edge};
      focusRing=new Style(typeof(Control));focusRing.Setters.Add(new Setter(Control.TemplateProperty,template));focusRing.Seal();
      return focusRing;
    }
    Style ToolStyle(){
      var style=new Style(typeof(ToolTip));
      style.Setters.Add(new Setter(System.Windows.Controls.ToolTip.FontFamilyProperty,Theme.UI));style.Setters.Add(new Setter(System.Windows.Controls.ToolTip.FontSizeProperty,12.5));
      style.Setters.Add(new Setter(System.Windows.Controls.ToolTip.BackgroundProperty,card));style.Setters.Add(new Setter(System.Windows.Controls.ToolTip.ForegroundProperty,ink));
      style.Setters.Add(new Setter(System.Windows.Controls.ToolTip.BorderBrushProperty,line));style.Setters.Add(new Setter(System.Windows.Controls.ToolTip.PaddingProperty,new Thickness(11,7,11,7)));
      style.Setters.Add(new Setter(System.Windows.Controls.ToolTip.MaxWidthProperty,380.0));
      style.Setters.Add(new Setter(Control.TemplateProperty,TemplateFor(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ToolTip'>
        <Border Margin='1' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='6' Padding='{TemplateBinding Padding}' Background='{TemplateBinding Background}'>
         <TextBlock Text='{Binding Content, RelativeSource={RelativeSource TemplatedParent}}' Foreground='{TemplateBinding Foreground}' TextWrapping='Wrap' LineHeight='19'/>
        </Border></ControlTemplate>")));
      return style;
    }
    Style menuStyle;
    ActionMenu ActionsMenu(){
      var menu=new ActionMenu{FontFamily=Theme.UI,FontSize=13,Foreground=ink,Background=card,BorderBrush=line,BorderThickness=new Thickness(1),Padding=new Thickness(5)};
      var border=new FrameworkElementFactory(typeof(Border));border.SetValue(Border.CornerRadiusProperty,new CornerRadius(9));
      border.SetValue(Border.BackgroundProperty,card);border.SetValue(Border.PaddingProperty,new Thickness(5));
      border.SetValue(Border.BorderBrushProperty,line);border.SetValue(Border.BorderThicknessProperty,new Thickness(1));
      border.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));menu.Template=new ControlTemplate(typeof(ContextMenu)){VisualTree=border};
      if(menuStyle==null){
      var row=new Style(typeof(MenuItem));
      row.Setters.Add(new Setter(MenuItem.TemplateProperty,TemplateFor(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='MenuItem'>
      <Border x:Name='item' Background='Transparent' Padding='12,7' CornerRadius='5' MinWidth='148'><ContentPresenter ContentSource='Header' /></Border>
      <ControlTemplate.Triggers><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='item' Property='Background' Value='"+hover+@"'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='item' Property='Opacity' Value='.4'/></Trigger></ControlTemplate.Triggers></ControlTemplate>")));
      menuStyle=row;}
      menu.Resources[typeof(MenuItem)]=menuStyle;
      menu.Opened+=delegate{MenuDismissal.Watch(menu);if(MotionOK){menu.Opacity=.35;Fade(menu,1,155);}};
      return menu;
    }
  }
}
