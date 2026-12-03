using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using ScnLauncher.Models;

namespace ScnLauncher.Services
{
    /// <summary>
    /// 3.6.1: what a dragged icon carries in the drag-and-drop data, as UTF-8 JSON bytes (never a .NET
    /// object), so another ScnLauncher process can read it and a foreign or broken payload is simply
    /// refused. <see cref="Instance"/> tells the source process apart from other ScnLauncher processes.
    /// </summary>
    [DataContract]
    public sealed class AppDragPayload
    {
        /// <summary>Clipboard/drag format of an icon (UTF-8 JSON in a memory stream).</summary>
        public const string Format = "ScnLauncher.AppItem.Json.v1";

        /// <summary>Clipboard/drag format of a row drag (UTF-8 instance id only; rows never leave their window).</summary>
        public const string RowFormat = "ScnLauncher.Row.v1";

        /// <summary>Current payload version.</summary>
        public const int CurrentVersion = 1;

        /// <summary>Largest payload accepted (64 KB).</summary>
        public const int MaxBytes = 64 * 1024;

        /// <summary>Id of this process, written by drag sources and compared by drop targets.</summary>
        public static string ProcessInstance { get; } = Guid.NewGuid().ToString("N");

        /// <summary>Payload version (1).</summary>
        [DataMember(Order = 0)] public int Version { get; set; }

        /// <summary>Id of the process that started the drag.</summary>
        [DataMember(Order = 1)] public string? Instance { get; set; }

        /// <summary>The dragged icon (name, path, kind) as stored in the settings file.</summary>
        [DataMember(Order = 2)] public AppDto? App { get; set; }

        /// <summary>True when the payload was written by this process (in-window drag).</summary>
        public bool IsFromThisProcess => string.Equals(Instance, ProcessInstance, StringComparison.Ordinal);

        /// <summary>UTF-8 JSON bytes for <paramref name="app"/> dragged from process <paramref name="instance"/>.</summary>
        public static byte[] ToUtf8(AppDto app, string instance)
        {
            if (app == null) throw new ArgumentNullException(nameof(app));
            var p = new AppDragPayload
            {
                Version = CurrentVersion,
                Instance = instance,
                App = new AppDto { Name = app.Name ?? "", Path = app.Path ?? "", Kind = app.Kind }
            };
            using (var ms = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(AppDragPayload)).WriteObject(ms, p);
                return ms.ToArray();
            }
        }

        /// <summary>
        /// Reads a payload from drag data (<see cref="Stream"/>, <c>byte[]</c> or <see cref="string"/>).
        /// False for anything else: null, empty, too large, not JSON, another version, no path,
        /// control characters in the path. Never throws.
        /// </summary>
        public static bool TryRead(object? data, out AppDragPayload payload)
        {
            payload = null!;
            try
            {
                byte[]? bytes = null;
                switch (data)
                {
                    case byte[] b:
                        bytes = b;
                        break;
                    case string s:
                        if (s.Length > MaxBytes) return false;
                        bytes = Encoding.UTF8.GetBytes(s);
                        break;
                    case Stream st:
                        using (var ms = new MemoryStream())
                        {
                            if (st.CanSeek) st.Position = 0;
                            var buf = new byte[8192];
                            int n;
                            while ((n = st.Read(buf, 0, buf.Length)) > 0)
                            {
                                ms.Write(buf, 0, n);
                                if (ms.Length > MaxBytes) return false;
                            }
                            bytes = ms.ToArray();
                        }
                        break;
                }
                if (bytes == null || bytes.Length == 0 || bytes.Length > MaxBytes) return false;
                // A drag stream can be padded with NULs (HGLOBAL size): cut at the first one.
                int end = Array.IndexOf(bytes, (byte)0);
                if (end == 0) return false;
                if (end > 0) Array.Resize(ref bytes, end);
                int start = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
                AppDragPayload? p;
                using (var ms = new MemoryStream(bytes, start, bytes.Length - start))
                    p = new DataContractJsonSerializer(typeof(AppDragPayload)).ReadObject(ms) as AppDragPayload;
                if (p == null || p.Version != CurrentVersion || p.App == null || string.IsNullOrWhiteSpace(p.Instance)) return false;
                var path = p.App.Path?.Trim() ?? "";
                if (path.Length == 0 || path.Length > 32767) return false;
                foreach (var c in path) if (char.IsControl(c)) return false;
                p.App.Path = path;
                p.App.Name = (p.App.Name ?? "").Trim();
                if (p.App.Kind != null && p.App.Kind != "File" && p.App.Kind != "Folder" && p.App.Kind != "Shell") p.App.Kind = null;
                payload = p;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>UTF-8 bytes of a row-drag marker for process <paramref name="instance"/>.</summary>
        public static byte[] RowMarker(string instance) => Encoding.UTF8.GetBytes(instance ?? "");

        /// <summary>True when a row-drag marker comes from this process. Never throws.</summary>
        public static bool IsOwnRowMarker(object? data)
        {
            try
            {
                string? text = data switch
                {
                    string s => s,
                    byte[] b => Encoding.UTF8.GetString(b),
                    Stream st => ReadAll(st),
                    _ => null
                };
                return text != null && string.Equals(text.TrimEnd('\0').Trim(), ProcessInstance, StringComparison.Ordinal);
            }
            catch (Exception)
            {
                return false;
            }
        }

        static string? ReadAll(Stream st)
        {
            if (st.CanSeek) st.Position = 0;
            using (var ms = new MemoryStream())
            {
                var buf = new byte[256];
                int n;
                while ((n = st.Read(buf, 0, buf.Length)) > 0)
                {
                    ms.Write(buf, 0, n);
                    if (ms.Length > 1024) return null;
                }
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }
    }

    /// <summary>
    /// 3.6.1: when the drop-position marker (icon gap or row insertion line) must be cleared, so a
    /// cancelled, failed or foreign drag can never leave it behind. The window calls the event methods
    /// and clears the markers whenever one returns true.
    /// </summary>
    public sealed class DropMarkerTracker
    {
        int _seq;

        /// <summary>True while a marker is shown.</summary>
        public bool IsVisible { get; private set; }

        /// <summary>A DragOver arrived (it may or may not show a marker).</summary>
        public void DragOver() => _seq++;

        /// <summary>A DragOver showed (or moved) a marker.</summary>
        public void Shown()
        {
            _seq++;
            IsVisible = true;
        }

        /// <summary>DragLeave: returns a token for <see cref="LeaveElapsed"/> (DragLeave also fires between child elements).</summary>
        public int DragLeave() => _seq;

        /// <summary>A short delay after DragLeave: true (clear) when no DragOver arrived since.</summary>
        public bool LeaveElapsed(int token)
        {
            if (token != _seq) return false;
            Reset();
            return true;
        }

        /// <summary>Drop (handled or not, local or foreign): always clear.</summary>
        public bool Drop()
        {
            Reset();
            return true;
        }

        /// <summary>The drag started by this window ended (dropped, cancelled or failed): always clear.</summary>
        public bool DragSourceEnded()
        {
            Reset();
            return true;
        }

        /// <summary>The window was deactivated: clear when a marker is shown.</summary>
        public bool Deactivated() => ResetIfVisible();

        /// <summary>
        /// A mouse move reached the window: no OLE drag is running over it (the drag loop captures the mouse),
        /// unless this window is the drag source. Clear when a marker is shown.
        /// </summary>
        public bool MouseMove(bool dragSourceActive) => !dragSourceActive && ResetIfVisible();

        bool ResetIfVisible()
        {
            if (!IsVisible) return false;
            Reset();
            return true;
        }

        void Reset()
        {
            _seq++;
            IsVisible = false;
        }
    }
}
