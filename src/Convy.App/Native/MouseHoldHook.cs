using Convy.App.Infrastructure;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Convy.Core;

namespace Convy.App.Native;

/// <summary>
/// Beobachtet die linke Maustaste. Ein kurzer Klick oder ein Ziehen vor Ablauf der Haltezeit
/// bleibt unangetastet. Nach 500 ms wird das Menü geöffnet; der Hook bleibt selbst sehr kurz.
/// </summary>
internal sealed class MouseHoldHook : IDisposable
{
    readonly Dispatcher _dispatcher;
    readonly NativeMethods.HookProc _mouseProc;
    readonly NativeMethods.HookProc _keyProc;
    IntPtr _mouseHook;
    IntPtr _keyHook;
    bool _down;
    bool _armed;
    bool _swallowNextUp;
    int _downX, _downY;
    DispatcherTimer? _timer;

    public bool Paused { get; set; }
    public int HoldMilliseconds { get; set; } = LayoutMetrics.DefaultHoldMilliseconds;
    public bool MenuOpen { get; set; }
    public Func<int, int, bool>? IsPointOnMenu { get; set; }

    public event Action<int, int>? HoldReached;
    public event Action<int, int>? MenuMouseMove;
    public event Action? EscapePressed;
    public event Action? ClickOutside;

    public int DragThresholdX { get; }
    public int DragThresholdY { get; }

    public MouseHoldHook() : this(Dispatcher.CurrentDispatcher) { }

    public MouseHoldHook(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
        _mouseProc = MouseProc;
        _keyProc = KeyProc;
        int cx, cy;
        try
        {
            cx = NativeMethods.GetSystemMetrics(NativeMethods.SM_CXDRAG);
            cy = NativeMethods.GetSystemMetrics(NativeMethods.SM_CYDRAG);
        }
        catch
        {
            cx = LayoutMetrics.DragThresholdFallback;
            cy = LayoutMetrics.DragThresholdFallback;
        }
        DragThresholdX = Math.Max(LayoutMetrics.DragThresholdFallback, cx > 0 ? cx : LayoutMetrics.DragThresholdFallback);
        DragThresholdY = Math.Max(LayoutMetrics.DragThresholdFallback, cy > 0 ? cy : LayoutMetrics.DragThresholdFallback);
    }

    public MouseHoldHook Start()
    {
        if (_mouseHook != IntPtr.Zero) return this;
        var module = NativeMethods.GetModuleHandle(null);
        _mouseHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _mouseProc, module, 0);
        _keyHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _keyProc, module, 0);
        if (_mouseHook == IntPtr.Zero)
            Log.Error("Maus-Hook konnte nicht gesetzt werden (SetWindowsHookEx).");
        return this;
    }

    IntPtr MouseProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            var msg = (int)wParam;
            var data = Marshal.PtrToStructure<NativeMethods.MSLLHOOKSTRUCT>(lParam);
            var x = data.Pt.X;
            var y = data.Pt.Y;

            if (_swallowNextUp && msg == NativeMethods.WM_LBUTTONUP)
            {
                _swallowNextUp = false;
                return (IntPtr)1;
            }

            if (MenuOpen)
            {
                if (msg == NativeMethods.WM_MOUSEMOVE)
                    _dispatcher.BeginInvoke(() => MenuMouseMove?.Invoke(x, y));
                else if (msg == NativeMethods.WM_LBUTTONDOWN)
                {
                    var onMenu = IsPointOnMenu?.Invoke(x, y) ?? false;
                    if (!onMenu)
                    {
                        _dispatcher.BeginInvoke(() => ClickOutside?.Invoke());
                    }
                }
                else if (msg == NativeMethods.WM_RBUTTONDOWN)
                    _dispatcher.BeginInvoke(() => ClickOutside?.Invoke());
            }
            else if (!Paused)
            {
                if (msg == NativeMethods.WM_LBUTTONDOWN)
                {
                    _down = true;
                    _armed = true;
                    _downX = x;
                    _downY = y;
                    _dispatcher.BeginInvoke(StartTimer);
                }
                else if (msg == NativeMethods.WM_MOUSEMOVE && _armed && _down)
                {
                    if (Math.Abs(x - _downX) >= DragThresholdX || Math.Abs(y - _downY) >= DragThresholdY)
                        _dispatcher.BeginInvoke(CancelHold);
                }
                else if (msg == NativeMethods.WM_LBUTTONUP)
                    _dispatcher.BeginInvoke(CancelHold);
            }
        }
        return NativeMethods.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
    }

    IntPtr KeyProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && MenuOpen)
        {
            var msg = (int)wParam;
            if (msg is NativeMethods.WM_KEYDOWN or NativeMethods.WM_SYSKEYDOWN)
            {
                var data = Marshal.PtrToStructure<NativeMethods.KBDLLHOOKSTRUCT>(lParam);
                if (data.VkCode == NativeMethods.VK_ESCAPE)
                {
                    _dispatcher.BeginInvoke(() => EscapePressed?.Invoke());
                    return (IntPtr)1;
                }
            }
        }
        return NativeMethods.CallNextHookEx(_keyHook, nCode, wParam, lParam);
    }

    void StartTimer()
    {
        _timer?.Stop();
        _timer = new DispatcherTimer(DispatcherPriority.Background, _dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(Math.Clamp(HoldMilliseconds, LayoutMetrics.MinHoldMilliseconds, LayoutMetrics.MaxHoldMilliseconds))
        };
        _timer.Tick += OnTick;
        _timer.Start();
    }

    void OnTick(object? sender, EventArgs e)
    {
        if (_timer is null) return;
        _timer.Stop();
        _timer.Tick -= OnTick;
        if (!_armed || !_down) return;
        _armed = false;
        var x = _downX;
        var y = _downY;
        HoldReached?.Invoke(x, y);
    }

    void CancelHold()
    {
        _armed = false;
        _down = false;
        if (_timer is not null)
        {
            _timer.Stop();
            _timer.Tick -= OnTick;
            _timer = null;
        }
    }

    public void NotifyMenuOpened()
    {
        MenuOpen = true;
        _armed = false;
        _swallowNextUp = true;
        NativeMethods.SynthesizeLeftUp();
        _down = false;
        if (_timer is not null)
        {
            _timer.Stop();
            _timer.Tick -= OnTick;
            _timer = null;
        }
    }

    public void NotifyMenuClosed()
    {
        MenuOpen = false;
        _swallowNextUp = false;
    }

    public void Dispose()
    {
        CancelHold();
        if (_mouseHook != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_mouseHook);
            _mouseHook = IntPtr.Zero;
        }
        if (_keyHook != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_keyHook);
            _keyHook = IntPtr.Zero;
        }
        GC.SuppressFinalize(this);
    }
}
