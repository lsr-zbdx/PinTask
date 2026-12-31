using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Linq;

namespace PinTask {
  public partial class Board {
    const double MinZoom=.60,MaxZoom=2,BaseWidth=268,BaseHeight=76;
    Border boardFrame;
    System.Windows.Media.Effects.Effect frameShadow;
    readonly ScaleTransform boardZoom=new ScaleTransform(1,1);
    double chosenHeight,spacing=-1;
    static double CompactAmount(double zoom){return Math.Min(1,Math.Max(0,(1-zoom)/.35));}
    double BoardZoom{get{return boardZoom.ScaleX;}}
    double MaxBoardWidth(Rect area){return Math.Max(1,area.Width-14);}
    double NaturalWidth(){
      double wanted=BaseWidth,compact=CompactAmount(Look.BoardScale);
      foreach(var task in m.Tasks.Where(Logic.Live)){
        var text=Txt(ListTitle(task),Theme.BoardText);text.FontFamily=FontFamily;
        TextOptions.SetTextFormattingMode(text,compact>0?TextFormattingMode.Ideal:TextFormattingMode.Display);
        wanted=Math.Max(wanted,TextExtent(text)+85+gripWidth-7*compact);
        if(wanted>=600)return 600;
      }
      return wanted;
    }
    void PreviewBoardSize(){
      var area=IsLoaded?WorkArea():SystemParameters.WorkArea;
      var z=Look.BoardScale;
      ApplyBoardSize(area,Look.AutoWidth?NaturalWidth()*z:Look.Width,Look.BoardHeight,z);
      QueueInk();
    }
    void ApplyBoardSize(Rect area,double width,double height,double zoom){
      zoom=Math.Max(MinZoom,Math.Min(MaxZoom,zoom));
      var amount=CompactAmount(zoom);
      if(spacing!=amount){
        spacing=amount;
        foreach(var row in labels)row.SetSpacing(amount);
      }
      boardZoom.ScaleX=boardZoom.ScaleY=zoom;
      chosenHeight=height<=0?0:Math.Max(BaseHeight*zoom,height);
      // A whole-window bitmap effect would rasterize text before the scale transform.
      boardFrame.Effect=zoom==1?frameShadow:null;
      boardFrame.UseLayoutRounding=zoom==1;
      // Leave one device-independent pixel of slack at the bottom when the
      // scaled height is rounded down by Windows, avoiding a spurious scrollbar.
      list.Padding=M(6,7,6,chosenHeight>0&&zoom!=1?5.5:7);
      boardFrame.Margin=new Thickness(9*zoom);
      SetBoardHeights(area);
      SizeGrips();
      Width=Math.Min(MaxBoardWidth(area),Math.Max(BaseWidth*zoom,width));
    }
    void SetBoardHeights(Rect area){
      MaxHeight=area.Height;
      var z=BoardZoom;
      if(chosenHeight==0){
        surface.Height=double.NaN;
        list.MaxHeight=Math.Max(60,area.Height*.75/z-70);
      }else{
        // Keep the footer inside a manually sized frame. On a one-line board
        // it may temporarily need extra space for the bottom controls.
        var min=toolsStrip.Visibility==Visibility.Visible?(BaseHeight+Theme.ToolsHeight)*z:BaseHeight*z;
        surface.Height=Math.Min(area.Height,Math.Max(chosenHeight,min));
        list.MaxHeight=double.PositiveInfinity;
      }
    }
    double ReserveForTools(){
      if(Look.PassClicks||toolsStrip==null||toolsStrip.Visibility==Visibility.Visible)return 0;
      return chosenHeight==0?Theme.ToolsHeight*BoardZoom:
        Math.Max(0,(BaseHeight+Theme.ToolsHeight)*BoardZoom-chosenHeight);
    }
    void BuildBoardFrame(){
      var footer=BoardTools();
      var shell=Bar(Dock(footer,System.Windows.Controls.Dock.Bottom),list);
      boardFrame=Frame(shell,true);frameShadow=boardFrame.Effect;boardFrame.LayoutTransform=boardZoom;
      // Entering a resize edge alone must not move the bottom target.
      boardFrame.MouseEnter+=delegate{if(!SizingBoard&&!rightHeld)ShowBoardTools(true);};
      surface=new Grid();surface.Children.Add(boardFrame);
      footer.IsVisibleChanged+=delegate{
        if(footer==toolsStrip&&chosenHeight>0&&!SizingBoard)SetBoardHeights(WorkArea());
      };
      spacing=-1;AddGrips();PreviewBoardSize();
    }
  }
}
