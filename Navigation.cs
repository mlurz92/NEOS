using System.Runtime.InteropServices;
partial class MainWindow
{
    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    static extern nint SetDrawing(nint hwnd, uint message, nint enabled, nint unused);
    readonly Panel marker = new() { BackColor = Color.FromArgb(87, 218, 250), Enabled = false };
    readonly System.Windows.Forms.Timer motion = new() { Interval = 15 };
    long started;
    int origin;
    int marked = -1;
    void AttachMarker(Panel sidebar)
    {
        sidebar.Controls.Add(marker);
        marker.BringToFront();
        motion.Tick += (_, _) =>
        {
            var t = Math.Clamp((Environment.TickCount64 - started) / 150d, 0, 1);
            marker.Top = (int)Math.Round(origin + (nav[page].Top - origin) * (1 - Math.Pow(1 - t, 3)));
            if (t >= 1) motion.Stop();
        };
        Disposed += (_, _) => motion.Dispose();
    }
    void Highlight()
    {
        if (marked == page) return;
        motion.Stop();
        if (marked >= 0) nav[marked].BackColor = navy;
        nav[page].BackColor = blue;
        marker.Size = new Size(P(4), nav[page].Height);
        if (marked < 0 || !Visible || SystemInformation.HighContrast || !SystemInformation.IsMenuAnimationEnabled || SystemInformation.TerminalServerSession)
            marker.Top = nav[page].Top;
        else
        {
            origin = marker.Top;
            started = Environment.TickCount64;
            motion.Start();
        }
        marked = page;
    }
    void Render()
    {
        // Keep the previous frame until the replacement layout is complete.
        var handle = surface.IsHandleCreated && surface.Visible ? surface.Handle : IntPtr.Zero;
        if (handle != IntPtr.Zero) SetDrawing(handle, 11, 0, 0);
        surface.SuspendLayout(); bar.SuspendLayout(); body.SuspendLayout();
        try { BuildPage(); }
        finally
        {
            try { body.ResumeLayout(true); bar.ResumeLayout(true); surface.ResumeLayout(true); }
            finally
            {
                if (handle != IntPtr.Zero && surface.IsHandleCreated && surface.Handle == handle)
                {
                    SetDrawing(handle, 11, 1, 0);
                    surface.Invalidate(true);
                }
            }
        }
        Highlight();
    }
}
