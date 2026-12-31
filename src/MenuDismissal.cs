using System;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using System.Windows.Media;

namespace PinTask {
  internal sealed class ActionMenu : ContextMenu {
    // WPF can raise Closed after its exit animation. Release the row highlight
    // immediately, before the pointer reaches another row or reopens this one.
    internal event Action Dismissed;
    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e){
      base.OnPropertyChanged(e);
      if(e.Property==IsOpenProperty&&!(bool)e.NewValue&&Dismissed!=null)Dismissed();
    }
  }

  // The menu itself has a separate Popup. Only consume input routed to the
  // originating window, so menu commands and other applications stay untouched.
  internal sealed class MenuDismissal {
    static readonly ConditionalWeakTable<Window,MenuDismissal> owners =
      new ConditionalWeakTable<Window,MenuDismissal>();
    ActionMenu open;
    MouseButton? cancelled;
    int pressStamp;
    bool inDispatch;
    MenuDismissal(Window owner){
      owner.AddHandler(Mouse.PreviewMouseDownEvent,new MouseButtonEventHandler(OnPress),true);
      owner.AddHandler(Mouse.PreviewMouseUpEvent,new MouseButtonEventHandler(OnRelease),true);
    }
    internal static MenuDismissal Attach(Window owner){
      return owners.GetValue(owner,window=>new MenuDismissal(window));
    }
    internal static void Watch(ActionMenu popup){
      if(popup.PlacementTarget==null)return;
      var owner=Window.GetWindow(popup.PlacementTarget);
      if(owner==null)return;
      var guard=Attach(owner);
      guard.open=popup;guard.cancelled=null;guard.inDispatch=false;
      // While WPF releases capture it can hit-test again before the owner
      // sees PreviewMouseDown. Keep underlying controls out of that hit test.
      var host=owner.Content as Grid;
      var shield=new Border{Background=Brushes.Transparent};
      if(host!=null){
        Grid.SetColumnSpan(shield,Math.Max(1,host.ColumnDefinitions.Count));
        Grid.SetRowSpan(shield,Math.Max(1,host.RowDefinitions.Count));
        Panel.SetZIndex(shield,int.MaxValue);
        host.Children.Add(shield);
      }
      popup.AddHandler(Mouse.PreviewMouseDownOutsideCapturedElementEvent,
        new MouseButtonEventHandler(guard.Outside),true);
      popup.Dismissed+=delegate{
        if(guard.open==popup)guard.open=null;
        if(host!=null)host.Dispatcher.BeginInvoke(DispatcherPriority.Send,
          new Action(()=>host.Children.Remove(shield)));
      };
      popup.Closed+=delegate{
        popup.RemoveHandler(Mouse.PreviewMouseDownOutsideCapturedElementEvent,
          new MouseButtonEventHandler(guard.Outside));
      };
    }
    void Outside(object sender,MouseButtonEventArgs e){
      // WPF may close the popup during capture and promote the same input with
      // a new timestamp. Limit protection to this dispatch, not a debounce timer.
      cancelled=e.ChangedButton;pressStamp=e.Timestamp;
      inDispatch=true;
      ((ContextMenu)sender).Dispatcher.BeginInvoke(DispatcherPriority.Send,
        new Action(()=>inDispatch=false));
    }
    void OnPress(object sender,MouseButtonEventArgs e){
      bool replay=cancelled==e.ChangedButton&&(inDispatch||pressStamp==e.Timestamp);
      cancelled=null;inDispatch=false;
      if(!replay&&(open==null||!open.IsOpen))return;
      e.Handled=true;
      cancelled=e.ChangedButton;pressStamp=e.Timestamp;
      if(open!=null&&open.IsOpen)open.IsOpen=false;
    }
    void OnRelease(object sender,MouseButtonEventArgs e){
      if(cancelled!=e.ChangedButton)return;
      e.Handled=true;cancelled=null;inDispatch=false;
    }
  }
}
