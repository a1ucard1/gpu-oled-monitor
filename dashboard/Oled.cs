using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Text;
using System.Net;
using System.Drawing;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using System.Runtime.InteropServices;
using Windows.Media.Control;
using Manager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;

class Oled
{
    const string game = "APEX_ROTATION", ev = "DISPLAY";
    static string root = AppDomain.CurrentDomain.BaseDirectory;
    static string props = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"SteelSeries\SteelSeries Engine 3\coreProps.json");
    static string config = Path.Combine(root, "seconds.txt");
    static volatile int duration = 5;
    static string[] labels =
    {
        "TIDAL track",
        "Combined stats"
    };
    static volatile string status = "Connecting";
    static volatile bool done;
    static bool testMode;
    static JavaScriptSerializer json = new JavaScriptSerializer();
    static string url;
    static Manager manager;
    static string last = "", title, artist;
    static Stopwatch clock = Stopwatch.StartNew();
    static long trackStart = -1000000;
    static IntPtr gpu;
    [DllImport(@"C:\Windows\System32\nvml.dll")]
    static extern int nvmlInit_v2();
    [DllImport(@"C:\Windows\System32\nvml.dll")]
    static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr d);
    [DllImport(@"C:\Windows\System32\nvml.dll")]
    static extern int nvmlDeviceGetTemperature(IntPtr d, uint i, out uint temp);
    [DllImport(@"C:\Windows\System32\nvml.dll")]
    static extern int nvmlDeviceGetUtilizationRates(IntPtr d, out ulong rates);
    [DllImport("kernel32.dll")]
    static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    static long prevIdle, prevTotal;
    static string[] cpu =
    {
        "CPU --%"
    }, video =
    {
        "GPU -- C",
        "Load --%"
    };
    static void Sample()
    {
        long idle, k, u;
        GetSystemTimes(out idle, out k, out u);
        long delta = k + u - prevTotal;
        if (delta > 0)
            cpu[0] = "CPU " + Math.Max(0, Math.Round(100.0 * (1 - (idle - prevIdle) / (double)delta))) + "%";
        prevTotal = k + u;
        prevIdle = idle;
        video[0] = "GPU -- C";
        video[1] = "Load --%";
        try
        {
            if (gpu == IntPtr.Zero)
            {
                if (nvmlInit_v2() != 0)
                    return;
                nvmlDeviceGetHandleByIndex_v2(0, out gpu);
            }

            uint t;
            ulong r;
            if (nvmlDeviceGetTemperature(gpu, 0, out t) == 0)
                video[0] = "GPU " + t + " C";
            if (nvmlDeviceGetUtilizationRates(gpu, out r) == 0)
                video[1] = "Load " + (uint)r + "%";
        }
        catch
        {
            video[0] = "GPU -- C";
        }
    }

    static void Track()
    {
        try
        {
            if (manager == null)
                manager = Manager.RequestAsync().AsTask().GetAwaiter().GetResult();
            foreach (var s in manager.GetSessions())
            {
                if (!s.SourceAppUserModelId.Equals("com.squirrel.TIDAL.TIDAL", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (s.GetPlaybackInfo().PlaybackStatus != GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                    continue;
                var p = s.TryGetMediaPropertiesAsync().AsTask().GetAwaiter().GetResult();
                if (String.IsNullOrWhiteSpace(p.Title))
                    continue;
                string key = p.Title + "\n" + p.Artist + "\n" + p.AlbumTitle;
                if (key != last)
                {
                    last = key;
                    title = p.Title;
                    artist = p.Artist;
                    trackStart = clock.ElapsedMilliseconds;
                }

                return;
            }
        }
        catch
        {
            manager = null;
        }
    }

    static string Temperature()
    {
        try
        {
            using (var map = MemoryMappedFile.OpenExisting(@"Local\ApexOLED.Ryzen.v1", MemoryMappedFileRights.Read))
            using (var view = map.CreateViewAccessor(0, 8, MemoryMappedFileAccess.Read))
            {
                ulong value = view.ReadUInt64(0);
                uint age = unchecked((uint)Environment.TickCount - (uint)(value >> 32));
                uint raw = (uint)value;
                if (age <= 8000 && raw > 0 && raw < 13000)
                    return Math.Round(raw / 100.0) + " C";
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }

        return null;
    }

    static void StartReader()
    {
        if (Temperature() != null)
            return;
        var file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "ApexOLED", "Ryzen.exe");
        if (!File.Exists(file))
        {
            MessageBox.Show("The optional Ryzen reader is missing from Program Files\\ApexOLED.");
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(file) { UseShellExecute = true, Verb = "runas", WorkingDirectory = Path.GetDirectoryName(file), WindowStyle = ProcessWindowStyle.Hidden });
        }
        catch (System.ComponentModel.Win32Exception e)
        {
            if (e.NativeErrorCode != 1223)
                MessageBox.Show(e.Message);
        }
    }

    static void Center(Graphics g, Font f, string text, int x, int y, int w, int h)
    {
        using (var fmt = new StringFormat(StringFormat.GenericTypographic))
        {
            fmt.Alignment = StringAlignment.Center;
            fmt.LineAlignment = StringAlignment.Center;
            fmt.FormatFlags |= StringFormatFlags.NoWrap;
            g.DrawString(text, f, Brushes.White, new RectangleF(x, y, w, h), fmt);
        }
    }

    static int[] Dashboard(string temp, bool preview)
    {
        int[] bytes = new int[640];
        using (var b = new Bitmap(128, 40))
        using (var font = new Font("Consolas", 13, FontStyle.Bold, GraphicsUnit.Pixel))
        using (var small = new Font("Consolas", 11, FontStyle.Bold, GraphicsUnit.Pixel))
        {
            using (var g = Graphics.FromImage(b))
            {
                g.Clear(Color.Black);
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.SingleBitPerPixelGridFit;
                Center(g, font, "CPU " + (temp ?? "-- C").Replace(" ", ""), 0, 1, 63, 19);
                Center(g, font, video[0].Replace(" C", "C"), 65, 1, 63, 19);
                Center(g, small, cpu[0].Replace("CPU ", "Usage "), 0, 20, 63, 18);
                Center(g, small, video[1].Replace("Load ", "Usage "), 65, 20, 63, 18);
            }

            for (int y = 0; y < 40; y++)
                for (int x = 0; x < 128; x++)
                    if (b.GetPixel(x, y).R > 127)
                        bytes[y * 16 + x / 8] |= 128 >> (x % 8);
            if (preview)
                b.Save(Path.Combine(root, "preview.png"), System.Drawing.Imaging.ImageFormat.Png);
        }

        return bytes;
    }

    static void Post(string path, object body)
    {
        var req = (HttpWebRequest)WebRequest.Create(url + path);
        req.Proxy = null;
        req.Timeout = 1500;
        req.ReadWriteTimeout = 1500;
        req.Method = "POST";
        req.AllowAutoRedirect = false;
        req.ContentType = "application/json";
        var b = Encoding.UTF8.GetBytes(json.Serialize(body));
        req.ContentLength = b.Length;
        using (var stream = req.GetRequestStream())
            stream.Write(b, 0, b.Length);
        using (var res = req.GetResponse())
        {
        }
    }

    static void Connect()
    {
        var a = json.Deserialize<System.Collections.Generic.Dictionary<string, string>>(File.ReadAllText(props))["address"];
        if (!System.Text.RegularExpressions.Regex.IsMatch(a, @"^127\.0\.0\.1:[0-9]{1,5}$"))
            throw new IOException();
        url = "http://" + a + "/";
        Post("game_metadata", new { game, game_display_name = "Apex OLED dashboard", developer = "Local", deinitialize_timer_length_ms = 5000 });
        var handler = json.DeserializeObject(@"{""device-type"":""screened-128x40"",""zone"":""one"",""mode"":""screen"",""datas"":[{""lines"":[{""has-text"":true,""context-frame-key"":""top""},{""has-text"":true,""context-frame-key"":""bottom""}]}]}");
        Post("bind_game_event", new { game, @event = ev, min_value = 0, max_value = 100, handlers = new[] { handler } });
        var img = new System.Collections.Generic.Dictionary<string, object>
        {
            {
                "device-type",
                "screened-128x40"
            },
            {
                "zone",
                "one"
            },
            {
                "mode",
                "screen"
            },
            {
                "datas",
                new[]
                {
                    new System.Collections.Generic.Dictionary<string, object>
                    {
                        {
                            "has-text",
                            false
                        },
                        {
                            "image-data",
                            new int[640]
                        }
                    }
                }
            }
        };
        Post("bind_game_event", new { game, @event = "DASHBOARD", min_value = 0, max_value = 100, handlers = new[] { img } });
    }

    static void Loop()
    {
        int seq = 0;
        while (!done)
        {
            try
            {
                if (url == null)
                    Connect();
                Sample();
                Track();
                long now = clock.ElapsedMilliseconds;
                bool music = now - trackStart < duration * 1000L;
                string temp = music ? null : Temperature();
                object frame = music ? (object)new
                {
                    top = title,
                    bottom = artist
                }

                : new System.Collections.Generic.Dictionary<string, object>
                {
                    {
                        "image-data-128x40",
                        Dashboard(temp, false)
                    }
                };
                Post("game_event", new { game, @event = music ? ev : "DASHBOARD", data = new { value = seq++ % 101, frame } });
                status = labels[music ? 0 : 1] + (temp == null ? " sent" : " sent with CPU temp");
            }
            catch (Exception e)
            {
                url = null;
                status = "Retrying " + e.GetType().Name;
            }

            if (testMode)
                Console.WriteLine(status);
            if (testMode && (seq >= 8 || url == null))
            {
                Environment.ExitCode = url == null ? 1 : 0;
                return;
            }

            Thread.Sleep(url == null ? 3000 : 950);
        }
    }

    static void Edit()
    {
        using (var f = new Form
        {
            Text = "Apex OLED timing",
            ClientSize = new Size(316, 128),
            StartPosition = FormStartPosition.CenterScreen,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false
        }

        )
        {
            f.Controls.Add(new Label { Left = 18, Top = 22, Width = 170, Text = "TIDAL track (seconds)" });
            var field = new NumericUpDown
            {
                Left = 204,
                Top = 18,
                Width = 88,
                Minimum = 1,
                Maximum = 600,
                Value = duration
            };
            f.Controls.Add(field);
            f.Controls.Add(new Label { Left = 18, Top = 55, Width = 280, Text = "Track info appears when the song changes." });
            var save = new Button
            {
                Text = "Save",
                Left = 211,
                Top = 88,
                Width = 80,
                DialogResult = DialogResult.OK
            };
            f.Controls.Add(save);
            f.AcceptButton = save;
            if (f.ShowDialog() == DialogResult.OK)
            {
                duration = (int)field.Value;
                File.WriteAllText(config, duration.ToString());
            }
        }
    }

    [STAThread]
    static void Main(string[] args)
    {
        testMode = args.Length > 0 && args[0] == "test";
        if (args.Length > 0 && args[0] == "preview")
        {
            Sample();
            Thread.Sleep(400);
            Sample();
            Dashboard(Temperature(), true);
            return;
        }

        bool first;
        using (var mutex = new Mutex(true, @"Local\ApexOledRotation", out first))
        {
            if (!first)
                return;
            try
            {
                var data = File.ReadAllLines(config);
                duration = Math.Max(1, Math.Min(600, int.Parse(data[0])));
            }
            catch
            {
            }

            if (testMode)
            {
                Loop();
                return;
            }

            Application.EnableVisualStyles();
            ServicePointManager.Expect100Continue = false;
            var menu = new ContextMenuStrip();
            var state = menu.Items.Add("Connecting");
            state.Enabled = false;
            menu.Opening += (s, e) => state.Text = status;
            menu.Items.Add("Start Ryzen reader (admin)", null, (s, e) => StartReader());
            menu.Items.Add("Track duration...", null, (s, e) => Edit());
            menu.Items.Add("Exit", null, (s, e) => Application.Exit());
            using (var icon = new NotifyIcon
            {
                Icon = SystemIcons.Information,
                Text = "Apex OLED dashboard",
                ContextMenuStrip = menu,
                Visible = true
            }

            )
            {
                icon.DoubleClick += (s, e) => Edit();
                new Thread(Loop)
                {
                    IsBackground = true
                }.Start();
                Application.Run();
                done = true;
                icon.Visible = false;
            }
        }
    }
}
