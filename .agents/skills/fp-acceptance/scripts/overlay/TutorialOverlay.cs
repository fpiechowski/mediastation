// Tutorial overlay of fp-acceptance: a transparent, topmost, click-through window that never activates.
// acceptance.py writes the scene to a JSON state file; this window polls it and animates the changes.
// It also speaks narration itself, so the transcript is revealed word by word in step with the voice.
// Compiled by overlay.ps1 with Windows PowerShell's Add-Type, so the code stays within C# 5.

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Speech.Synthesis;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace FpAcceptance
{
    public static class TutorialOverlay
    {
        public static void Run(string statePath, string ackPath, string logPath)
        {
            // Without DPI awareness Windows stretches the window's bitmap on a scaled 4K screen and the text blurs.
            try { if (!Native.SetProcessDpiAwarenessContext(new IntPtr(-4))) Native.SetProcessDPIAware(); }
            catch (EntryPointNotFoundException) { Native.SetProcessDPIAware(); }
            var app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            // A drawing error must not take the overlay away in the middle of an acceptance: log it and go on.
            app.DispatcherUnhandledException += delegate(object sender, DispatcherUnhandledExceptionEventArgs e)
            {
                try { File.AppendAllText(logPath, DateTime.Now.ToString("o") + " " + e.Exception + Environment.NewLine); } catch (Exception) { }
                e.Handled = true;
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
            {
                try { File.AppendAllText(logPath, DateTime.Now.ToString("o") + " fatal " + e.ExceptionObject + Environment.NewLine); } catch (Exception) { }
            };
            // Why the overlay left the screen, for `overlay status` when it is gone unasked.
            app.SessionEnding += delegate(object sender, SessionEndingCancelEventArgs e) { Note(logPath, "session ending: " + e.ReasonSessionEnding); };
            app.Exit += delegate(object sender, ExitEventArgs e) { Note(logPath, "exit " + e.ApplicationExitCode); };
            var window = new OverlayWindow(statePath, ackPath);
            window.Closed += delegate { Note(logPath, "window closed, stop requested: " + window.StopRequested); };
            app.Run(window);
        }

        static void Note(string logPath, string line)
        {
            try { File.AppendAllText(logPath, DateTime.Now.ToString("o") + " " + line + Environment.NewLine); } catch (Exception) { }
        }
    }

    internal static class Native
    {
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_LAYERED = 0x80000, WS_EX_NOACTIVATE = 0x8000000, WS_EX_TOPMOST = 0x8;
        public const uint WDA_EXCLUDEFROMCAPTURE = 0x11;
        public const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOACTIVATE = 0x10, SWP_NOOWNERZORDER = 0x200;

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] public static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);
        [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern bool SetWindowDisplayAffinity(IntPtr hwnd, uint affinity);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    }

    internal sealed class OverlayWindow : Window
    {
        static readonly Color You = Rgb(0xFF, 0xC8, 0x57), Demo = Rgb(0x5E, 0xE1, 0xFF), Ok = Rgb(0x5B, 0xD9, 0x8A), Bad = Rgb(0xFF, 0x6B, 0x6B);
        static readonly Color Glass = Color.FromArgb(0xD6, 0x0E, 0x10, 0x16), Text = Rgb(0xE6, 0xE8, 0xEB), Muted = Rgb(0x9A, 0xA0, 0xA6);

        readonly string statePath, ackPath;
        readonly JavaScriptSerializer json = new JavaScriptSerializer();
        readonly Canvas root = new Canvas();
        readonly DispatcherTimer poll = new DispatcherTimer();
        readonly SpeechSynthesizer synth = new SpeechSynthesizer();
        readonly Dictionary<string, string> ids = new Dictionary<string, string>();
        readonly Dictionary<string, List<UIElement>> parts = new Dictionary<string, List<UIElement>>();
        Dictionary<string, object> labels = new Dictionary<string, object>();
        IntPtr hwnd;
        bool? capturable;
        public bool StopRequested;
        double u = 1;
        int ticks;

        // Narration in progress: its id, the two runs of its transcript and the text being revealed.
        string narrationId, narrationText;
        Run said, todo;
        Ellipse talkRing;
        DispatcherTimer typer, narrationHide;
        int typed;
        double narrationHold = 6;

        // The hint on screen: what its keycaps and pips are, so a new active key or status updates it in place.
        Dictionary<string, object> hint;
        Rect hintTarget = Rect.Empty;
        bool hintHasTarget;
        List<Border> keycaps = new List<Border>();
        List<Border> pips = new List<Border>();
        TextBlock hintNote;
        List<Action> calmers;
        DispatcherTimer calm;
        Shape ring, ringPulse;
        Border callout;

        public OverlayWindow(string statePath, string ackPath)
        {
            this.statePath = statePath;
            this.ackPath = ackPath;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowActivated = false;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            Focusable = false;
            IsHitTestVisible = false;
            Left = 0;
            Top = 0;
            Width = SystemParameters.PrimaryScreenWidth;
            Height = SystemParameters.PrimaryScreenHeight;
            Title = "fp-acceptance overlay";
            Content = root;
            u = Height / 1080.0;
            TextOptions.SetTextFormattingMode(root, TextFormattingMode.Display);
            SourceInitialized += delegate
            {
                hwnd = new WindowInteropHelper(this).Handle;
                long style = Native.GetWindowLongPtr(hwnd, Native.GWL_EXSTYLE).ToInt64();
                style |= Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW | Native.WS_EX_LAYERED | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOPMOST;
                Native.SetWindowLongPtr(hwnd, Native.GWL_EXSTYLE, new IntPtr(style));
                // The agent's screenshots locate anchors in the app; the overlay must not cover what they show.
                Native.SetWindowDisplayAffinity(hwnd, Native.WDA_EXCLUDEFROMCAPTURE);
            };
            Loaded += delegate
            {
                WriteAck(null, false, null, true);
                poll.Interval = TimeSpan.FromMilliseconds(100);
                poll.Tick += delegate { Tick(); };
                poll.Start();
            };
            synth.SetOutputToDefaultAudioDevice();
            synth.SpeakProgress += delegate(object s, SpeakProgressEventArgs e)
            {
                int end = e.CharacterPosition + e.CharacterCount;
                Dispatcher.BeginInvoke(new Action(delegate { Reveal(end); }));
            };
            synth.SpeakCompleted += delegate(object s, SpeakCompletedEventArgs e)
            {
                string id = e.UserState as string;
                bool cancelled = e.Cancelled;
                Dispatcher.BeginInvoke(new Action(delegate { if (!cancelled) NarrationDone(id, true, null); }));
            };
        }

        static Color Rgb(byte r, byte g, byte b) { return Color.FromRgb(r, g, b); }
        static SolidColorBrush Brush(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
        static SolidColorBrush Brush(Color c, double opacity) { return Brush(Color.FromArgb((byte)(opacity * 255), c.R, c.G, c.B)); }

        string Label(string key, string fallback)
        {
            object value;
            return labels != null && labels.TryGetValue(key, out value) && value != null ? value.ToString() : fallback;
        }

        // ------------------------------------------------------------------ state

        void Tick()
        {
            if (++ticks % 10 == 0 && hwnd != IntPtr.Zero)
            {
                // A full-screen app that is topmost itself would cover a stale order; re-assert it without activation.
                Native.SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOMOVE | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
            }
            Dictionary<string, object> state;
            try
            {
                state = json.Deserialize<Dictionary<string, object>>(File.ReadAllText(statePath));
            }
            catch (Exception)
            {
                return; // the writer replaces the file atomically; a read that loses the race retries on the next tick
            }
            if (state == null) return;
            if (Truthy(Get(state, "stop")))
            {
                synth.SpeakAsyncCancelAll();
                poll.Stop();
                StopRequested = true;
                Close();
                return;
            }
            bool wantCapture = Truthy(Get(state, "capturable"));
            if (hwnd != IntPtr.Zero && capturable != wantCapture)
            {
                // Normally hidden from capture; `overlay start --capturable` shows it in screenshots for a check of its look.
                Native.SetWindowDisplayAffinity(hwnd, wantCapture ? 0u : Native.WDA_EXCLUDEFROMCAPTURE);
                capturable = wantCapture;
            }
            var newLabels = Get(state, "labels") as Dictionary<string, object>;
            if (newLabels != null) labels = newLabels;
            Apply(state, "banner", ShowBanner);
            Apply(state, "countdown", ShowCountdown);
            Apply(state, "hint", ShowHint);
            Apply(state, "narration", ShowNarration);
            Apply(state, "flash", ShowFlash);
            Apply(state, "ask", ShowAsk);
        }

        void Apply(Dictionary<string, object> state, string name, Action<Dictionary<string, object>> show)
        {
            var part = Get(state, name) as Dictionary<string, object>;
            string id = part == null ? null : Str(part, "id") + "/" + Str(part, "rev");
            string seen;
            ids.TryGetValue(name, out seen);
            if (id == seen) return;
            ids[name] = id;
            show(part);
        }

        static object Get(Dictionary<string, object> map, string key)
        {
            object value;
            return map != null && map.TryGetValue(key, out value) ? value : null;
        }

        static string Str(Dictionary<string, object> map, string key)
        {
            object value = Get(map, key);
            return value == null ? null : Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
        }

        static double Num(object value, double fallback)
        {
            if (value == null) return fallback;
            try { return Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture); } catch (Exception) { return fallback; }
        }

        static bool Truthy(object value) { return value is bool && (bool)value; }

        static List<string> Strings(object value)
        {
            var list = new List<string>();
            var items = value as IEnumerable;
            if (items == null || value is string) return list;
            foreach (object item in items) if (item != null) list.Add(item.ToString());
            return list;
        }

        static List<double> Numbers(object value)
        {
            var list = new List<double>();
            var items = value as IEnumerable;
            if (items == null || value is string) return list;
            foreach (object item in items) list.Add(Num(item, 0));
            return list;
        }

        void WriteAck(string narration, bool spoken, string reason, bool ready)
        {
            var ack = new Dictionary<string, object>();
            ack["pid"] = System.Diagnostics.Process.GetCurrentProcess().Id;
            ack["ready"] = ready;
            ack["narration"] = narration;
            ack["spoken"] = spoken;
            ack["reason"] = reason;
            try
            {
                string temporary = ackPath + ".tmp";
                File.WriteAllText(temporary, json.Serialize(ack));
                if (File.Exists(ackPath)) File.Replace(temporary, ackPath, null);
                else File.Move(temporary, ackPath);
            }
            catch (Exception)
            {
                // a reader holding the file; the next narration writes again
            }
        }

        // ------------------------------------------------------------------ geometry

        // An anchor is a rect [x, y, w, h] or a point [x, y] in fractions of the screen, or a named region.
        bool Target(Dictionary<string, object> part, out Rect rect)
        {
            var r = Numbers(Get(part, "rect"));
            if (r.Count == 4)
            {
                rect = new Rect(r[0] * Width, r[1] * Height, Math.Max(1, r[2] * Width), Math.Max(1, r[3] * Height));
                return true;
            }
            var p = Numbers(Get(part, "point"));
            if (p.Count == 2)
            {
                double size = 110 * u;
                rect = new Rect(p[0] * Width - size / 2, p[1] * Height - size / 2, size, size);
                return true;
            }
            rect = Rect.Empty;
            return false;
        }

        Point Region(string region, Size size)
        {
            double m = 56 * u;
            double left = m, center = (Width - size.Width) / 2, right = Width - size.Width - m;
            double top = m + 120 * u, middle = (Height - size.Height) / 2, bottom = Height - size.Height - m;
            switch (region ?? "")
            {
                case "top-left": return new Point(left, top);
                case "top": return new Point(center, top);
                case "top-right": return new Point(right, top);
                case "left": return new Point(left, middle);
                case "center": return new Point(center, middle);
                case "right": return new Point(right, middle);
                case "bottom": return new Point(center, bottom);
                case "bottom-right": return new Point(right, bottom);
                default: return new Point(left, bottom);
            }
        }

        Point Clamp(Point p, Size size)
        {
            double m = 24 * u;
            return new Point(Math.Max(m, Math.Min(p.X, Width - size.Width - m)), Math.Max(m, Math.Min(p.Y, Height - size.Height - m)));
        }

        static Size Measure(FrameworkElement element)
        {
            element.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return element.DesiredSize;
        }

        void Place(UIElement element, Point p)
        {
            Canvas.SetLeft(element, p.X);
            Canvas.SetTop(element, p.Y);
        }

        // ------------------------------------------------------------------ animation helpers

        static T Smooth<T>(T timeline) where T : Timeline
        {
            Timeline.SetDesiredFrameRate(timeline, 30); // a 4K layered window redraws on every frame; 30 fps halves the cost
            return timeline;
        }

        static DoubleAnimation Anim(double from, double to, double ms)
        {
            return Smooth(new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }

        void Add(string part, UIElement element)
        {
            List<UIElement> list;
            if (!parts.TryGetValue(part, out list)) parts[part] = list = new List<UIElement>();
            list.Add(element);
            root.Children.Add(element);
        }

        void Remove(string part, double ms)
        {
            List<UIElement> list;
            if (!parts.TryGetValue(part, out list)) return;
            parts.Remove(part);
            foreach (UIElement element in list)
            {
                UIElement gone = element;
                var fade = Anim(gone.Opacity, 0, ms);
                fade.Completed += delegate { root.Children.Remove(gone); };
                gone.BeginAnimation(OpacityProperty, fade);
            }
        }

        static void Enter(FrameworkElement element, double dx, double dy, double ms)
        {
            var move = new TranslateTransform(dx, dy);
            element.RenderTransform = move;
            element.BeginAnimation(OpacityProperty, Anim(0, 1, ms));
            var ease = new BackEase { Amplitude = 0.35, EasingMode = EasingMode.EaseOut };
            var x = Smooth(new DoubleAnimation(dx, 0, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease });
            var y = Smooth(new DoubleAnimation(dy, 0, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease });
            move.BeginAnimation(TranslateTransform.XProperty, x);
            move.BeginAnimation(TranslateTransform.YProperty, y);
        }

        // Endless animations redraw the full-screen layered window on every frame (about a third of a core at 4K),
        // so a hint pulses while it is new and then holds still; a still ring costs nothing.
        void Calmable(Action stop)
        {
            if (calmers != null) calmers.Add(stop);
        }

        void StartCalm(double seconds)
        {
            if (calm != null) calm.Stop();
            var stops = calmers;
            calm = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
            calm.Tick += delegate { calm.Stop(); foreach (Action stop in stops) stop(); stops.Clear(); };
            calm.Start();
        }

        static void Pop(FrameworkElement element, double ms)
        {
            var scale = new ScaleTransform(0.4, 0.4);
            element.RenderTransformOrigin = new Point(0.5, 0.5);
            element.RenderTransform = scale;
            var ease = new ElasticEase { Oscillations = 1, Springiness = 4, EasingMode = EasingMode.EaseOut };
            var grow = Smooth(new DoubleAnimation(0.4, 1, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease });
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
            element.BeginAnimation(OpacityProperty, Anim(0, 1, ms / 3));
        }

        void Pulse(UIElement element, double scaleTo, double ms)
        {
            Calmable(delegate { element.BeginAnimation(OpacityProperty, null); element.Opacity = 0; });
            var scale = new ScaleTransform(1, 1);
            element.RenderTransformOrigin = new Point(0.5, 0.5);
            element.RenderTransform = scale;
            var grow = Smooth(new DoubleAnimation(1, scaleTo, TimeSpan.FromMilliseconds(ms)) { RepeatBehavior = RepeatBehavior.Forever });
            var fade = Smooth(new DoubleAnimation(0.9, 0, TimeSpan.FromMilliseconds(ms)) { RepeatBehavior = RepeatBehavior.Forever });
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
            element.BeginAnimation(OpacityProperty, fade);
        }

        void Blink(UIElement element)
        {
            Calmable(delegate { element.BeginAnimation(OpacityProperty, null); element.Opacity = 1; });
            element.BeginAnimation(OpacityProperty, Smooth(new DoubleAnimation(1, 0.35, TimeSpan.FromMilliseconds(700)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever }));
        }

        // ------------------------------------------------------------------ building blocks

        Border Card(Color accent, double width)
        {
            return new Border
            {
                Width = width,
                Background = Brush(Glass),
                BorderBrush = Brush(accent, 0.55),
                BorderThickness = new Thickness(1.5 * u),
                CornerRadius = new CornerRadius(18 * u),
                Padding = new Thickness(20 * u, 16 * u, 20 * u, 18 * u),
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 40 * u, ShadowDepth = 10 * u, Opacity = 0.6 },
            };
        }

        UIElement Badge(string text, Color color, bool blink)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var dot = new Ellipse { Width = 10 * u, Height = 10 * u, Fill = Brush(color), Margin = new Thickness(0, 0, 8 * u, 0), VerticalAlignment = VerticalAlignment.Center,
                                    Effect = new DropShadowEffect { Color = color, BlurRadius = 12 * u, ShadowDepth = 0, Opacity = 1 } };
            if (blink) Blink(dot);
            row.Children.Add(dot);
            row.Children.Add(new TextBlock { Text = text.ToUpperInvariant(), Foreground = Brush(color), FontWeight = FontWeights.Bold, FontSize = 14 * u, VerticalAlignment = VerticalAlignment.Center });
            return row;
        }

        TextBlock Heading(string text, double size)
        {
            return new TextBlock { Text = text, Foreground = Brush(Text), FontSize = size * u, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap,
                                   FontFamily = new FontFamily("Segoe UI"), Margin = new Thickness(0, 8 * u, 0, 0) };
        }

        Border Keycap(string label)
        {
            var gradient = new RadialGradientBrush { GradientOrigin = new Point(0.35, 0.3), Center = new Point(0.4, 0.35), RadiusX = 0.9, RadiusY = 0.9 };
            gradient.GradientStops.Add(new GradientStop(Colors.White, 0));
            gradient.GradientStops.Add(new GradientStop(Rgb(0xCF, 0xD3, 0xDA), 0.6));
            gradient.GradientStops.Add(new GradientStop(Rgb(0x9A, 0xA0, 0xA6), 1));
            return new Border
            {
                MinWidth = 54 * u,
                Height = 54 * u,
                CornerRadius = new CornerRadius(label.Length <= 2 ? 27 * u : 14 * u),
                Padding = new Thickness(14 * u, 0, 14 * u, 0),
                Margin = new Thickness(0, 0, 10 * u, 0),
                Background = gradient,
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 14 * u, ShadowDepth = 4 * u, Opacity = 0.6 },
                Child = new TextBlock { Text = label, FontSize = 19 * u, FontWeight = FontWeights.ExtraBold, Foreground = Brush(Rgb(0x11, 0x11, 0x11)),
                                        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
            };
        }

        // ------------------------------------------------------------------ banner

        void ShowBanner(Dictionary<string, object> part)
        {
            Remove("banner", 300);
            if (part == null) return;
            var panel = new StackPanel { Width = Width };
            string kicker = Str(part, "kicker");
            if (!string.IsNullOrEmpty(kicker))
            {
                panel.Children.Add(new TextBlock { Text = kicker.ToUpperInvariant(), Foreground = Brush(Muted), FontSize = 15 * u, FontWeight = FontWeights.SemiBold,
                                                   HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 6 * u) });
            }
            var band = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            band.GradientStops.Add(new GradientStop(Color.FromArgb(0, 14, 16, 22), 0));
            band.GradientStops.Add(new GradientStop(Glass, 0.2));
            band.GradientStops.Add(new GradientStop(Glass, 0.8));
            band.GradientStops.Add(new GradientStop(Color.FromArgb(0, 14, 16, 22), 1));
            var title = new Border
            {
                Background = band,
                BorderBrush = Brush(Colors.White, 0.14),
                BorderThickness = new Thickness(0, 1 * u, 0, 1 * u),
                Padding = new Thickness(90 * u, 10 * u, 90 * u, 12 * u),
                HorizontalAlignment = HorizontalAlignment.Center,
                Child = new TextBlock { Text = Str(part, "title") ?? "", Foreground = Brush(Text), FontSize = 34 * u, FontWeight = FontWeights.Bold },
            };
            panel.Children.Add(title);
            Place(panel, new Point(0, 34 * u));
            Add("banner", panel);
            Enter(panel, 0, -40 * u, 650);
        }

        // ------------------------------------------------------------------ countdown (legacy mode)

        void ShowCountdown(Dictionary<string, object> part)
        {
            Remove("countdown", 150);
            if (part == null) return;
            var face = new Grid { Width = 230 * u, Height = 230 * u };
            face.Children.Add(new Ellipse { Fill = Brush(Glass), Stroke = Brush(You), StrokeThickness = 4 * u,
                                            Effect = new DropShadowEffect { Color = You, BlurRadius = 40 * u, ShadowDepth = 0, Opacity = 0.8 } });
            face.Children.Add(new TextBlock { Text = Str(part, "text") ?? "", FontSize = 120 * u, FontWeight = FontWeights.Black, Foreground = Brush(You),
                                              HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            Place(face, new Point((Width - 230 * u) / 2, (Height - 230 * u) / 2));
            Add("countdown", face);
            Pop(face, 450);
        }

        // ------------------------------------------------------------------ hint: ring, dim, pointer and callout

        void ShowHint(Dictionary<string, object> part)
        {
            bool sameHint = part != null && hint != null && Str(part, "id") == Str(hint, "id");
            if (sameHint)
            {
                hint = part;
                UpdateHint();
                return;
            }
            Remove("hint", 260);
            keycaps = new List<Border>();
            pips = new List<Border>();
            ring = ringPulse = null;
            callout = null;
            hint = part;
            if (calm != null) calm.Stop();
            calmers = null;
            if (part == null) return;
            calmers = new List<Action>();

            Color color = Str(part, "actor") == "demo" ? Demo : You;
            Rect target;
            hintHasTarget = Target(part, out target);
            hintTarget = target;

            if (hintHasTarget)
            {
                double pad = 8 * u, radius = 18 * u;
                var box = new Rect(target.X - pad, target.Y - pad, target.Width + 2 * pad, target.Height + 2 * pad);
                bool round = Numbers(Get(part, "point")).Count == 2;
                if (!Truthy(Get(part, "nodim")))
                {
                    var hole = new RectangleGeometry(box, round ? box.Width / 2 : radius, round ? box.Height / 2 : radius);
                    var dim = new System.Windows.Shapes.Path { Data = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(0, 0, Width, Height)), hole),
                                         Fill = Brush(Colors.Black, 0.42) };
                    Add("hint", dim);
                    dim.BeginAnimation(OpacityProperty, Anim(0, 1, 400));
                }
                ring = round ? (Shape)new Ellipse() : new Rectangle { RadiusX = radius, RadiusY = radius };
                ring.Width = box.Width;
                ring.Height = box.Height;
                ring.Stroke = Brush(color);
                ring.StrokeThickness = 4 * u;
                ring.Effect = new DropShadowEffect { Color = color, BlurRadius = 30 * u, ShadowDepth = 0, Opacity = 1 };
                Place(ring, box.TopLeft);
                Add("hint", ring);
                Pop(ring, 500);
                ringPulse = round ? (Shape)new Ellipse() : new Rectangle { RadiusX = radius, RadiusY = radius };
                ringPulse.Width = box.Width;
                ringPulse.Height = box.Height;
                ringPulse.Stroke = Brush(color);
                ringPulse.StrokeThickness = 3 * u;
                Place(ringPulse, box.TopLeft);
                Add("hint", ringPulse);
                Pulse(ringPulse, 1.12, 1400);
            }

            callout = Card(color, 470 * u);
            var body = new StackPanel();
            string tag = Str(part, "actor") == "demo" ? Label("demo", "Watch") : Label("you", "Your turn");
            body.Children.Add(Badge(tag, color, true));
            body.Children.Add(Heading(Str(part, "text") ?? "", 25));
            var keys = Strings(Get(part, "keys"));
            if (keys.Count > 0)
            {
                var row = new WrapPanel { Margin = new Thickness(0, 14 * u, 0, 0) };
                foreach (string key in keys)
                {
                    var cap = Keycap(key);
                    keycaps.Add(cap);
                    row.Children.Add(cap);
                }
                body.Children.Add(row);
            }
            var footer = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 16 * u, 0, 0) };
            var step = Numbers(Get(part, "step"));
            if (step.Count == 2 && step[1] > 1)
            {
                for (int i = 1; i <= (int)step[1]; i++)
                {
                    var pip = new Border { Width = 30 * u, Height = 6 * u, CornerRadius = new CornerRadius(3 * u), Margin = new Thickness(0, 0, 6 * u, 0), VerticalAlignment = VerticalAlignment.Center };
                    pips.Add(pip);
                    footer.Children.Add(pip);
                }
            }
            hintNote = new TextBlock { Foreground = Brush(Muted), FontSize = 15 * u, Margin = new Thickness(pips.Count > 0 ? 8 * u : 0, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            footer.Children.Add(hintNote);
            body.Children.Add(footer);
            callout.Child = body;
            Size size = Measure(callout);

            Point at;
            string side = "none";
            if (hintHasTarget) at = Beside(target, size, out side);
            else at = Region(Str(part, "region") ?? "right", size);
            Place(callout, at);
            Add("hint", callout);
            Enter(callout, side == "right" ? -30 * u : side == "left" ? 30 * u : 0, side == "below" ? -24 * u : side == "above" ? 24 * u : 18 * u, 520);

            if (hintHasTarget) AddPointer(target, new Rect(at, size), side, color);
            UpdateHint();
            StartCalm(Num(Get(part, "calm"), 8));
        }

        Point Beside(Rect target, Size size, out string side)
        {
            double gap = 34 * u, m = 24 * u;
            if (target.Bottom + gap + size.Height < Height - m) { side = "below"; return Clamp(new Point(target.Left, target.Bottom + gap), size); }
            if (target.Right + gap + size.Width < Width - m) { side = "right"; return Clamp(new Point(target.Right + gap, target.Top), size); }
            if (target.Top - gap - size.Height > m) { side = "above"; return Clamp(new Point(target.Left, target.Top - gap - size.Height), size); }
            side = "left";
            return Clamp(new Point(target.Left - gap - size.Width, target.Top), size);
        }

        // A bobbing chevron between the callout and the target, pointing at the target.
        void AddPointer(Rect target, Rect card, string side, Color color)
        {
            double s = 22 * u;
            var chevron = new Polygon { Points = new PointCollection { new Point(0, 0), new Point(2 * s, 0), new Point(s, 1.2 * s) }, Fill = Brush(color),
                                        Effect = new DropShadowEffect { Color = color, BlurRadius = 16 * u, ShadowDepth = 0, Opacity = 0.9 } };
            double angle, x, y, dx = 0, dy = 0;
            switch (side)
            {
                case "below": angle = 180; x = Math.Max(card.Left + 30 * u, Math.Min(target.Left + target.Width / 2, card.Right - 60 * u)) - s; y = card.Top - 1.6 * s; dy = -8 * u; break;
                case "above": angle = 0; x = Math.Max(card.Left + 30 * u, Math.Min(target.Left + target.Width / 2, card.Right - 60 * u)) - s; y = card.Bottom + 0.4 * s; dy = 8 * u; break;
                case "right": angle = 90; x = card.Left - 1.7 * s; y = card.Top + 40 * u; dx = -8 * u; break;
                default: angle = -90; x = card.Right + 0.3 * s; y = card.Top + 40 * u; dx = 8 * u; break;
            }
            var group = new TransformGroup();
            group.Children.Add(new RotateTransform(angle, s, 0.6 * s));
            var bob = new TranslateTransform();
            group.Children.Add(bob);
            chevron.RenderTransform = group;
            Calmable(delegate { bob.BeginAnimation(TranslateTransform.XProperty, null); bob.BeginAnimation(TranslateTransform.YProperty, null); });
            Place(chevron, new Point(x, y));
            Add("hint", chevron);
            bob.BeginAnimation(TranslateTransform.XProperty, Smooth(new DoubleAnimation(0, dx, TimeSpan.FromMilliseconds(550)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever }));
            bob.BeginAnimation(TranslateTransform.YProperty, Smooth(new DoubleAnimation(0, dy, TimeSpan.FromMilliseconds(550)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever }));
        }

        // Active key, step pips and status change in place, without a new entrance.
        void UpdateHint()
        {
            if (hint == null) return;
            Color color = Str(hint, "actor") == "demo" ? Demo : You;
            string status = Str(hint, "status") ?? "waiting";
            int active = (int)Num(Get(hint, "active"), -1);
            for (int i = 0; i < keycaps.Count; i++)
            {
                var cap = keycaps[i];
                bool now = i == active, pressed = active >= 0 && i < active;
                cap.Opacity = pressed ? 0.45 : 1;
                cap.Effect = now ? new DropShadowEffect { Color = color, BlurRadius = 28 * u, ShadowDepth = 0, Opacity = 1 }
                                 : new DropShadowEffect { Color = Colors.Black, BlurRadius = 14 * u, ShadowDepth = 4 * u, Opacity = 0.6 };
                if (now || (active < 0 && status == "waiting" && Str(hint, "actor") != "demo")) Press(cap);
                else cap.RenderTransform = null;
            }
            if (active >= 0 && calmers != null && calm != null && !calm.IsEnabled) StartCalm(4);
            var step = Numbers(Get(hint, "step"));
            for (int i = 0; i < pips.Count; i++)
            {
                int index = i + 1;
                Color pipColor = step.Count == 2 && index < step[0] ? Ok : step.Count == 2 && index == (int)step[0] ? (status == "done" ? Ok : color) : Rgb(0x3A, 0x3E, 0x47);
                pips[i].Background = Brush(pipColor);
            }
            string note = Str(hint, "note");
            if (string.IsNullOrEmpty(note))
            {
                if (status == "done") note = Label("done", "Done");
                else if (status == "miss") note = Label("missed", "No press seen");
                else if (step.Count == 2 && step[1] > 1) note = string.Format(Label("step", "step {0} of {1}"), (int)step[0], (int)step[1]);
                else if (Str(hint, "actor") != "demo") note = Label("waiting", "waiting for your press");
            }
            if (hintNote != null)
            {
                hintNote.Text = note ?? "";
                hintNote.Foreground = Brush(status == "done" ? Ok : status == "miss" ? Bad : Muted);
            }
            if (status == "done" || status == "miss")
            {
                Color end = status == "done" ? Ok : Bad;
                if (ring != null) { ring.Stroke = Brush(end); ring.Effect = new DropShadowEffect { Color = end, BlurRadius = 30 * u, ShadowDepth = 0, Opacity = 1 }; }
                if (ringPulse != null) ringPulse.Stroke = Brush(end);
                if (callout != null) callout.BorderBrush = Brush(end, 0.7);
                if (status == "done")
                {
                    // A completed step leaves the screen to the app after its flash.
                    string id = Str(hint, "id");
                    var later = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1800) };
                    later.Tick += delegate { later.Stop(); if (hint != null && Str(hint, "id") == id && Str(hint, "status") == "done") { Remove("hint", 400); hint = null; } };
                    later.Start();
                }
            }
        }

        void Press(Border cap)
        {
            var move = new TranslateTransform();
            Calmable(delegate { move.BeginAnimation(TranslateTransform.YProperty, null); });
            cap.RenderTransform = move;
            var frames = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(1100), RepeatBehavior = RepeatBehavior.Forever };
            frames.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromPercent(0)));
            frames.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromPercent(0.6)));
            frames.KeyFrames.Add(new EasingDoubleKeyFrame(5 * u, KeyTime.FromPercent(0.7)));
            frames.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromPercent(0.85)));
            move.BeginAnimation(TranslateTransform.YProperty, Smooth(frames));
        }

        // ------------------------------------------------------------------ narration: transcript in step with the voice

        void ShowNarration(Dictionary<string, object> part)
        {
            if (narrationHide != null) { narrationHide.Stop(); narrationHide = null; }
            if (typer != null) { typer.Stop(); typer = null; }
            synth.SpeakAsyncCancelAll();
            Remove("narration", 250);
            narrationId = null;
            if (part == null) return;

            narrationId = Str(part, "id");
            narrationText = Str(part, "text") ?? "";
            narrationHold = Num(Get(part, "hold"), 6);
            typed = 0;
            var card = Card(Demo, 560 * u);
            card.BorderBrush = Brush(Colors.White, 0.1);
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var avatar = new Grid { Width = 52 * u, Height = 52 * u, Margin = new Thickness(0, 2 * u, 16 * u, 0), VerticalAlignment = VerticalAlignment.Top };
            var face = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
            face.GradientStops.Add(new GradientStop(Demo, 0));
            face.GradientStops.Add(new GradientStop(Rgb(0x8A, 0x7D, 0xFF), 0.5));
            face.GradientStops.Add(new GradientStop(You, 1));
            avatar.Children.Add(new Ellipse { Fill = face });
            string speaker = Label("speaker", "Presenter");
            avatar.Children.Add(new TextBlock { Text = speaker.Substring(0, 1).ToUpperInvariant(), FontSize = 22 * u, FontWeight = FontWeights.Black, Foreground = Brush(Rgb(0x11, 0x11, 0x11)),
                                                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            talkRing = new Ellipse { Stroke = Brush(Demo), StrokeThickness = 2.5 * u, Margin = new Thickness(-6 * u) };
            avatar.Children.Add(talkRing);
            var hintCalmers = calmers;
            calmers = null;
            Pulse(talkRing, 1.25, 1200);
            calmers = hintCalmers;
            grid.Children.Add(avatar);
            var text = new StackPanel();
            text.Children.Add(new TextBlock { Text = speaker.ToUpperInvariant(), Foreground = Brush(Demo), FontWeight = FontWeights.Bold, FontSize = 14 * u });
            var transcript = new TextBlock { FontSize = 22 * u, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4 * u, 0, 0), LineHeight = 30 * u };
            said = new Run("") { Foreground = Brush(Text) };
            todo = new Run(narrationText) { Foreground = Brush(Rgb(0x6B, 0x70, 0x7A)) };
            transcript.Inlines.Add(said);
            transcript.Inlines.Add(todo);
            text.Children.Add(transcript);
            Grid.SetColumn(text, 1);
            grid.Children.Add(text);
            card.Child = grid;
            Size size = Measure(card);

            Rect near;
            Point at;
            if (Target(part, out near)) at = Clamp(new Point(near.Left, near.Bottom + 30 * u), size);
            else at = Region(Str(part, "region") ?? "bottom-left", size);
            // Keep the transcript off the hint's callout and target, the things the viewer must see.
            var mine = new Rect(at, size);
            if (callout != null && hint != null)
            {
                var other = new Rect(Canvas.GetLeft(callout), Canvas.GetTop(callout), callout.ActualWidth > 0 ? callout.ActualWidth : callout.DesiredSize.Width, callout.DesiredSize.Height);
                if (mine.IntersectsWith(other) || (hintHasTarget && mine.IntersectsWith(hintTarget)))
                {
                    at = Region(mine.Top > Height / 2 ? "top-left" : "bottom-left", size);
                    if (hintHasTarget && new Rect(at, size).IntersectsWith(hintTarget)) at = Region(mine.Top > Height / 2 ? "top-right" : "bottom-right", size);
                }
            }
            Place(card, at);
            Add("narration", card);
            Enter(card, -30 * u, 0, 500);

            string voice = Str(part, "voice");
            if (string.IsNullOrEmpty(voice))
            {
                StartTyping(null);
                return;
            }
            string reason = SelectVoice(voice);
            if (reason != null)
            {
                StartTyping(reason);
                return;
            }
            // SpeakCompleted carries no state of ours; remember which narration is speaking.
            speaking = narrationId;
            synth.SpeakAsync(narrationText);
        }

        string speaking;

        string SelectVoice(string wanted)
        {
            foreach (InstalledVoice voice in synth.GetInstalledVoices())
            {
                if (!voice.Enabled) continue;
                if (voice.VoiceInfo.Culture.Name.Equals(wanted, StringComparison.OrdinalIgnoreCase) || voice.VoiceInfo.Name.Equals(wanted, StringComparison.OrdinalIgnoreCase))
                {
                    synth.SelectVoice(voice.VoiceInfo.Name);
                    return null;
                }
            }
            return "no installed voice matches " + wanted;
        }

        // Without a voice the transcript types itself at a reading pace.
        void StartTyping(string reason)
        {
            string id = narrationId;
            typer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(45) };
            typer.Tick += delegate
            {
                if (narrationId != id) { typer.Stop(); return; }
                Reveal(Math.Min(narrationText.Length, typed + 1));
                if (typed >= narrationText.Length)
                {
                    typer.Stop();
                    NarrationDone(id, false, reason);
                }
            };
            typer.Start();
        }

        void Reveal(int end)
        {
            if (said == null || narrationText == null) return;
            end = Math.Max(typed, Math.Min(end, narrationText.Length));
            // Reveal whole words: SpeakProgress reports the word being spoken.
            while (end < narrationText.Length && !char.IsWhiteSpace(narrationText[end])) end++;
            typed = end;
            said.Text = narrationText.Substring(0, end);
            todo.Text = narrationText.Substring(end);
        }

        void NarrationDone(string id, bool spoken, string reason)
        {
            if (id == null) id = speaking;
            if (id != narrationId) return;
            speaking = null;
            Reveal(narrationText.Length);
            if (talkRing != null) { talkRing.BeginAnimation(OpacityProperty, null); talkRing.Opacity = 0; }
            WriteAck(id, spoken, reason, true);
            if (narrationHold >= 0)
            {
                narrationHide = new DispatcherTimer { Interval = TimeSpan.FromSeconds(Math.Max(0.5, narrationHold)) };
                narrationHide.Tick += delegate { narrationHide.Stop(); if (narrationId == id) { Remove("narration", 500); narrationId = null; } };
                narrationHide.Start();
            }
        }

        // ------------------------------------------------------------------ flash: a step done or missed

        void ShowFlash(Dictionary<string, object> part)
        {
            Remove("flash", 150);
            if (part == null) return;
            bool done = Str(part, "kind") != "miss";
            Color color = done ? Ok : Bad;
            Rect target;
            Point center = Target(part, out target) ? new Point(target.Left + target.Width / 2, target.Top + target.Height / 2)
                         : hintHasTarget && hint != null ? new Point(hintTarget.Left + hintTarget.Width / 2, hintTarget.Top + hintTarget.Height / 2)
                         : new Point(Width / 2, Height / 2);
            double d = 96 * u;
            var badge = new Grid { Width = 1.6 * d, Height = 1.6 * d };
            var burst = new Ellipse { Stroke = Brush(color), StrokeThickness = 4 * u };
            badge.Children.Add(burst);
            var hintCalmers = calmers;
            calmers = null;
            Pulse(burst, 1.5, 900);
            calmers = hintCalmers;
            var disc = new Grid { Width = d, Height = d };
            disc.Children.Add(new Ellipse { Fill = Brush(color), Effect = new DropShadowEffect { Color = color, BlurRadius = 40 * u, ShadowDepth = 0, Opacity = 1 } });
            disc.Children.Add(new TextBlock { Text = done ? "✓" : "✗", FontSize = 56 * u, FontWeight = FontWeights.Black, Foreground = Brush(Rgb(0x0B, 0x2A, 0x17)),
                                              HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -4 * u, 0, 0) });
            badge.Children.Add(disc);
            Place(badge, new Point(center.X - 0.8 * d, center.Y - 0.8 * d));
            Add("flash", badge);
            Pop(disc, 600);
            string text = Str(part, "text");
            if (!string.IsNullOrEmpty(text))
            {
                var toast = new Border { Background = Brush(done ? Rgb(0x14, 0x3C, 0x24) : Rgb(0x4A, 0x18, 0x18), 0.94), BorderBrush = Brush(color), BorderThickness = new Thickness(1.5 * u),
                                         CornerRadius = new CornerRadius(30 * u), Padding = new Thickness(20 * u, 10 * u, 20 * u, 12 * u),
                                         Child = new TextBlock { Text = text, FontSize = 20 * u, FontWeight = FontWeights.SemiBold, Foreground = Brush(done ? Rgb(0xC8, 0xF7, 0xDA) : Rgb(0xFF, 0xD6, 0xD6)) } };
                Size size = Measure(toast);
                Place(toast, Clamp(new Point(center.X - size.Width / 2, center.Y + 0.9 * d), size));
                Add("flash", toast);
                Enter(toast, 0, 16 * u, 450);
            }
            string id = Str(part, "id");
            var later = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Num(Get(part, "ms"), 2200)) };
            later.Tick += delegate { later.Stop(); string seen; ids.TryGetValue("flash", out seen); if (seen != null && seen.StartsWith(id + "/")) Remove("flash", 500); };
            later.Start();
        }

        // ------------------------------------------------------------------ question card

        void ShowAsk(Dictionary<string, object> part)
        {
            Remove("ask", 300);
            if (part == null) return;
            var card = Card(You, 560 * u);
            card.BorderBrush = Brush(You, 0.6);
            card.Effect = new DropShadowEffect { Color = You, BlurRadius = 50 * u, ShadowDepth = 0, Opacity = 0.35 };
            var body = new StackPanel();
            body.Children.Add(Badge(Label("ask", "Your verdict"), You, false));
            body.Children.Add(Heading(Str(part, "text") ?? "", 26));
            var options = Strings(Get(part, "options"));
            if (options.Count > 0)
            {
                var row = new UniformGrid { Rows = 1, Margin = new Thickness(0, 16 * u, 0, 0) };
                for (int i = 0; i < options.Count; i++)
                {
                    Color c = i == 0 ? Ok : i == options.Count - 1 ? Bad : Muted;
                    row.Children.Add(new Border { Margin = new Thickness(0, 0, i < options.Count - 1 ? 10 * u : 0, 0), Padding = new Thickness(10 * u), CornerRadius = new CornerRadius(12 * u),
                                                  Background = Brush(Rgb(0x1B, 0x1F, 0x27)), BorderBrush = Brush(c), BorderThickness = new Thickness(1.5 * u),
                                                  Child = new TextBlock { Text = options[i], FontSize = 19 * u, FontWeight = FontWeights.SemiBold, Foreground = Brush(Text), HorizontalAlignment = HorizontalAlignment.Center, TextWrapping = TextWrapping.Wrap } });
                }
                body.Children.Add(row);
            }
            body.Children.Add(new TextBlock { Text = Label("answer", "Answer in the conversation"), Foreground = Brush(Muted), FontSize = 15 * u, Margin = new Thickness(0, 12 * u, 0, 0), TextWrapping = TextWrapping.Wrap });
            card.Child = body;
            Size size = Measure(card);
            Place(card, Region(Str(part, "region") ?? "bottom-right", size));
            Add("ask", card);
            Pop(card, 550);
        }
    }
}
