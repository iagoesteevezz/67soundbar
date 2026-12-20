using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SixSeven
{
    /// <summary>
    /// Watches the default output device, makes single volume steps stop at 67
    /// and raises <see cref="Reached"/> every time the volume lands there.
    /// </summary>
    class VolumeWatcher : IDisposable, IAudioEndpointVolumeCallback, IMMNotificationClient
    {
        const int Target = 67;

        // Windows moves 2 at a time, but rounds up to even after stepping off an
        // odd value, so 67 + one step lands on 70.
        const int MaxStepUp = 3, MaxStepDown = 2;

        const int Render = 0, Multimedia = 1, ClsCtxAll = 23;

        // Tags our own volume changes so they are never corrected again.
        static Guid ownContext = new Guid("67676767-6767-6767-6767-676767676767");

        readonly Control ui;
        readonly IMMDeviceEnumerator enumerator;
        IAudioEndpointVolume endpoint;
        int last;

        public bool Enabled = true;
        public event Action Reached;
        public event Action<int> Changed;

        /// <param name="ui">Control with a created handle; all work is done on its thread.</param>
        public VolumeWatcher(Control ui)
        {
            this.ui = ui;
            enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            enumerator.RegisterEndpointNotificationCallback(this);
            Attach();
        }

        void Attach()
        {
            Detach();
            IMMDevice device;
            if (enumerator.GetDefaultAudioEndpoint(Render, Multimedia, out device) != 0) return; // no output device

            try
            {
                Guid iid = typeof(IAudioEndpointVolume).GUID;
                object instance;
                device.Activate(ref iid, ClsCtxAll, IntPtr.Zero, out instance);
                endpoint = (IAudioEndpointVolume)instance;
                float level;
                endpoint.GetMasterVolumeLevelScalar(out level);
                last = Percent(level);
                endpoint.RegisterControlChangeNotify(this);
            }
            catch (COMException) { endpoint = null; } // device vanished; the next default change reattaches
        }

        void Detach()
        {
            if (endpoint == null) return;
            try { endpoint.UnregisterControlChangeNotify(this); }
            catch (COMException) { }
            endpoint = null;
        }

        void OnVolume(IAudioEndpointVolume source, int now, bool own)
        {
            if (source != endpoint) return; // queued before a device switch
            int previous = last;
            last = now;
            if (Changed != null) Changed(now);
            if (own || !Enabled || now == previous) return;

            // While the mouse button is down the slider is being dragged: leave it alone.
            int wanted = Control.MouseButtons == MouseButtons.None ? Correct(previous, now) : now;
            if (wanted != now)
            {
                try { endpoint.SetMasterVolumeLevelScalar(wanted / 100f, ref ownContext); }
                catch (COMException) { return; }
                last = wanted;
                if (Changed != null) Changed(wanted);
            }

            if (wanted == Target && Reached != null) Reached();
        }

        /// <summary>Where a volume change should end: 66 &lt;-&gt; 67 &lt;-&gt; 68 for single steps, untouched otherwise.</summary>
        static int Correct(int previous, int now)
        {
            if (now - previous > MaxStepUp || previous - now > MaxStepDown) return now;
            if (previous == Target) return now > Target ? Target + 1 : Target - 1;
            bool crossed = (previous < Target) != (now < Target);
            return crossed ? Target : now;
        }

        static int Percent(float level) { return (int)Math.Round(level * 100); }

        void Post(Action action)
        {
            try { ui.BeginInvoke(action); }
            catch (InvalidOperationException) { } // shutting down
        }

        // ---- COM callbacks: arrive on audio threads and must return quickly ----

        int IAudioEndpointVolumeCallback.OnNotify(IntPtr data)
        {
            var n = (VolumeNotification)Marshal.PtrToStructure(data, typeof(VolumeNotification));
            IAudioEndpointVolume source = endpoint;
            Post(delegate { OnVolume(source, Percent(n.Level), n.Context == ownContext); });
            return 0;
        }

        void IMMNotificationClient.OnDefaultDeviceChanged(int flow, int role, string id)
        {
            if (flow == Render && role == Multimedia) Post(Attach);
        }

        void IMMNotificationClient.OnDeviceStateChanged(string id, int state) { }
        void IMMNotificationClient.OnDeviceAdded(string id) { }
        void IMMNotificationClient.OnDeviceRemoved(string id) { }
        void IMMNotificationClient.OnPropertyValueChanged(string id, PropertyKey key) { }

        public void Dispose()
        {
            Detach();
            enumerator.UnregisterEndpointNotificationCallback(this);
        }
    }
}
