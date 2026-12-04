using Windows.Devices.Input;
using Windows.Foundation;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Input;

namespace LitePdfViewer
{
    public sealed partial class MainPage
    {
        private ScrollBar documentVerticalBar;
        private NativeScrollIndicator documentScrollIndicator, thumbnailScrollIndicator;

        private void InitializeNativeScrollBars()
        {
            documentScrollIndicator = new NativeScrollIndicator(DocumentScroller, MainChrome);
            thumbnailScrollIndicator = new NativeScrollIndicator(ThumbnailScroller, MainChrome);
            DocumentScroller.Loaded += (sender, args) =>
            {
                documentVerticalBar = documentScrollIndicator.Bar;
            };
        }

        // Only native display states change. Range, template, geometry, capture,
        // mouse dragging, keyboard input and direct touch panning remain native.
        private sealed class NativeScrollIndicator
        {
            private readonly ScrollViewer owner;
            internal ScrollBar Bar { get; private set; }
            internal bool IsDragging { get { return dragging; } }
            private ScrollBarVisualStates visualStates;
            private Thumb thumb;
            private bool near, dragging, loaded;

            internal NativeScrollIndicator(ScrollViewer scroller, FrameworkElement proximityRoot)
            {
                owner = scroller;
                owner.Loaded += (sender, args) => { loaded = true; BindTemplate(); };
                owner.Unloaded += (sender, args) => { loaded = false; DetachTemplate(); };
                owner.LayoutUpdated += (sender, args) => { if (loaded && Bar == null) BindTemplate(); };
                proximityRoot.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler(PointerMoved), true);
                proximityRoot.AddHandler(UIElement.PointerEnteredEvent, new PointerEventHandler(PointerMoved), true);
                proximityRoot.AddHandler(UIElement.PointerExitedEvent, new PointerEventHandler(PointerExited), true);
                proximityRoot.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((sender, args) =>
                {
                    if (args.Pointer.PointerDeviceType == PointerDeviceType.Touch) SetNear(false);
                }), true);
            }

            private void BindTemplate()
            {
                DetachTemplate();
                owner.ApplyTemplate();
                Bar = FindNativeVerticalScrollBar(owner);
                if (Bar == null) return;
                Bar.ApplyTemplate();
                visualStates = ScrollBarVisualStates.Attach(Bar);
                thumb = FindThumb(Bar);
                if (thumb != null) { thumb.DragStarted += DragStarted; thumb.DragCompleted += DragCompleted; }
                Bar.Unloaded += BarUnloaded;
                ApplyStates();
            }

            private void BarUnloaded(object sender, RoutedEventArgs args) { DetachTemplate(); }
            private void DetachTemplate()
            {
                if (visualStates != null) visualStates.Detach();
                if (thumb != null) { thumb.DragStarted -= DragStarted; thumb.DragCompleted -= DragCompleted; }
                if (Bar != null) Bar.Unloaded -= BarUnloaded;
                visualStates = null; thumb = null; Bar = null; dragging = false;
            }

            private void PointerMoved(object sender, PointerRoutedEventArgs args)
            {
                var point = args.GetCurrentPoint(owner);
                if (point.PointerDevice.PointerDeviceType == PointerDeviceType.Mouse ||
                    (point.PointerDevice.PointerDeviceType == PointerDeviceType.Pen && !point.IsInContact))
                    UpdateProximity(point.Position);
            }

            private void PointerExited(object sender, PointerRoutedEventArgs args)
            {
                if (args.Pointer.PointerDeviceType == PointerDeviceType.Touch) return;
                if (args.OriginalSource == sender) SetNear(false);
                else UpdateProximity(args.GetCurrentPoint(owner).Position);
            }

            internal void UpdateProximity(Point point)
            {
                if (Bar == null) return;
                var origin = Bar.TransformToVisual(owner).TransformPoint(new Point());
                // Enter within 24 DIP of the track; leave at 36 DIP to avoid
                // flicker at the boundary. The detection surface captures no input.
                var distance = near ? 36 : 24;
                SetNear(point.X >= origin.X - distance && point.X <= origin.X + Bar.ActualWidth + distance &&
                    point.Y >= origin.Y && point.Y <= origin.Y + Bar.ActualHeight);
            }

            internal void SetNear(bool value)
            {
                if (near == value) return;
                near = value;
                ApplyStates();
            }

            private void DragStarted(object sender, DragStartedEventArgs args) { dragging = true; ApplyStates(); }
            private void DragCompleted(object sender, DragCompletedEventArgs args) { dragging = false; ApplyStates(); }

            private void ApplyStates()
            {
                if (visualStates != null) visualStates.Apply(Bar, near || dragging);
            }

            private static Thumb FindThumb(DependencyObject control)
            {
                for (int i = 0; i < VisualTreeHelper.GetChildrenCount(control); i++)
                {
                    var child = VisualTreeHelper.GetChild(control, i);
                    var found = child as Thumb;
                    if (found != null && found.Name == "VerticalThumb") return found;
                    found = FindThumb(child);
                    if (found != null) return found;
                }
                return null;
            }
        }

        private sealed class ScrollBarVisualStates : VisualStateManager
        {
            private readonly FrameworkElement root;
            private readonly VisualStateGroup indicators, conscious;
            private readonly VisualState compactThumb, expandedThumb, compactTrack, expandedTrack;
            private bool expanded;

            private ScrollBarVisualStates(FrameworkElement root)
            {
                this.root = root;
                foreach (var group in GetVisualStateGroups(root))
                {
                    if (group.Name == "ScrollingIndicatorStates")
                    {
                        indicators = group;
                        compactThumb = FindState(group, "TouchIndicator");
                        expandedThumb = FindState(group, "MouseIndicator");
                    }
                    else if (group.Name == "ConsciousStates")
                    {
                        conscious = group;
                        compactTrack = FindState(group, "CollapsedWithoutAnimation") ?? FindState(group, "Collapsed");
                        expandedTrack = FindState(group, "ExpandedWithoutAnimation") ?? FindState(group, "Expanded");
                    }
                }
            }

            internal static ScrollBarVisualStates Attach(ScrollBar bar)
            {
                if (VisualTreeHelper.GetChildrenCount(bar) == 0) return null;
                var root = VisualTreeHelper.GetChild(bar, 0) as FrameworkElement;
                if (root == null || GetCustomVisualStateManager(root) != null) return null;
                var states = new ScrollBarVisualStates(root);
                if (states.compactThumb == null || states.expandedThumb == null) return null;
                SetCustomVisualStateManager(root, states);
                return states;
            }

            internal void Detach()
            {
                if (GetCustomVisualStateManager(root) == this) root.ClearValue(CustomVisualStateManagerProperty);
            }

            internal void Apply(ScrollBar bar, bool expand)
            {
                expanded = expand;
                GoToState(bar, (expanded ? expandedThumb : compactThumb).Name, false);
                if (compactTrack != null && expandedTrack != null)
                    GoToState(bar, (expanded ? expandedTrack : compactTrack).Name, false);
            }

            protected override bool GoToStateCore(Control control, FrameworkElement templateRoot, string stateName,
                VisualStateGroup group, VisualState state, bool useTransitions)
            {
                // Reconcile native indicator requests before their storyboards start.
                // A delayed correction can leave both thumb visuals hidden for a frame.
                if (group == indicators)
                    state = expanded ? expandedThumb : compactThumb;
                else if (group == conscious && compactTrack != null && expandedTrack != null)
                    state = expanded ? expandedTrack : compactTrack;
                else
                    return base.GoToStateCore(control, templateRoot, stateName, group, state, useTransitions);

                return base.GoToStateCore(control, templateRoot, state.Name, group, state, false);
            }

            private static VisualState FindState(VisualStateGroup group, string name)
            {
                foreach (var state in group.States)
                    if (state.Name == name) return state;
                return null;
            }
        }

        private static ScrollBar FindNativeVerticalScrollBar(DependencyObject element)
        {
            var bar = element as ScrollBar;
            if (bar != null && bar.Name == "VerticalScrollBar" && bar.Orientation == Orientation.Vertical) return bar;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
            {
                var found = FindNativeVerticalScrollBar(VisualTreeHelper.GetChild(element, i));
                if (found != null) return found;
            }
            return null;
        }
    }
}
