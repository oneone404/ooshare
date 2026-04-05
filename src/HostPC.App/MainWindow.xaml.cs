using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using HostPC.Core.Interfaces;
using HostPC.Core.Models;
using HostPC.Core.Configuration;
using HostPC.Discovery.Services;
using HostPC.Registry.Services;
using HostPC.Input.Services;
using HostPC.Capture.Services;
using HostPC.CommandServer.Services;

namespace HostPC.App;

public partial class MainWindow : Window
{
    private readonly IInstanceDiscovery _discovery = null!;
    private readonly IInstanceRegistry _registry = null!;
    private readonly IInputEngine _input = null!;
    private readonly ICaptureEngine _capture = null!;
    private readonly ICoordinateMapper _mapper = null!;
    private readonly ICommandServer _server = null!;
    private readonly ObservableCollection<InstanceInfo> _instances = new();
    private System.Windows.Forms.NotifyIcon _notifyIcon = null!;
    private HostConfig _config = null!;

    private const string RunKeyName = "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Run";
    private const string AppName = "OOShare";

    public MainWindow()
    {
        try 
        {
            InitializeComponent();

            _config = ConfigManager.Load();

            _registry = new InstanceRegistryService();
            _discovery = new InstanceDiscoveryService(_config.AdbPath);
            _input = new Win32InputEngine(_registry);
            _capture = new GdiCaptureEngine(_registry);
            _mapper = new DefaultCoordinateMapper();
            _server = new WebSocketCommandServer(_input, _registry, _capture, _discovery, _mapper);

            LstInstances.ItemsSource = _instances;

            _capture.FrameReady += (s, frame) => {
                if (_server is WebSocketCommandServer wsServer) wsServer.PushFrame(frame);
            };

            _server.StartAsync(8080);
            
            SetupTrayIcon();

            this.Loaded += MainWindow_Loaded;
            
            // Đã tắt quét ngầm tự động để tiết kiệm tài nguyên.
            // Hệ thống sẽ quét khi nhận lệnh "scan" từ Dashboard.
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"FATAL ERROR: {ex.Message}");
        }
    }

    private void StartGlobalCapture(System.Collections.Generic.IEnumerable<InstanceInfo> list)
    {
        foreach (var inst in list)
        {
            if (!_capture.IsCapturing(inst.InstanceId))
            {
                _capture.StartCaptureAsync(inst.InstanceId);
                _capture.SetTargetFps(inst.InstanceId, 5); // Tốc độ preview mặc định cho tất cả
            }
        }
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        TxtSaaSUser.Text = _config.SaaSUsername;
        TxtSaaSPass.Password = _config.SaaSPassword;
        ChkAutoStart.IsChecked = IsAutoStartEnabled();
        ChkAutoLaunch.IsChecked = _config.AutoLaunchEnabled;
        TxtLaunchDisplay.Text = string.IsNullOrEmpty(_config.AutoLaunchIndexes) ? "Selected: None" : $"Selected: {_config.AutoLaunchIndexes}";

        var args = Environment.GetCommandLineArgs();
        bool isHiddenStartup = args.Contains("-hidden");

        if (isHiddenStartup)
        {
            this.WindowState = WindowState.Minimized;
            this.Hide();
        }

        if (_config.AutoLaunchEnabled && isHiddenStartup && !string.IsNullOrWhiteSpace(_config.AutoLaunchIndexes))
        {
            _ = ExecuteAutoLaunchAsync(_config.AutoLaunchIndexes);
        }

        // TỰ ĐỘNG LOGIN SAAS NGAY KHI MỞ APP (NẾU ĐÃ CÓ TK/MK)
        if (!string.IsNullOrEmpty(_config.SaaSUsername) && !string.IsNullOrEmpty(_config.SaaSPassword))
        {
            BtnSaaSLogin_Click(null, null);
        }
    }

    private void SetupTrayIcon()
    {
        _notifyIcon = new System.Windows.Forms.NotifyIcon
        {
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location),
            Text = "OOShare Controller",
            Visible = true
        };

        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Renderer = new MacMenuRenderer();
        menu.BackColor = System.Drawing.Color.White;
        menu.ShowImageMargin = false;
        menu.Font = new System.Drawing.Font("Segoe UI", 9F);

        var miOpen = new System.Windows.Forms.ToolStripMenuItem("Open");
        miOpen.ForeColor = System.Drawing.Color.FromArgb(40, 40, 40);
        miOpen.Padding = new System.Windows.Forms.Padding(8, 2, 25, 2);
        miOpen.Click += (s, e) => ShowWindow();
        menu.Items.Add(miOpen);

        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());

        var miEnd = new System.Windows.Forms.ToolStripMenuItem("End");
        miEnd.ForeColor = System.Drawing.Color.FromArgb(40, 40, 40);
        miEnd.Padding = new System.Windows.Forms.Padding(8, 2, 25, 2);
        miEnd.Click += (s, e) => {
            _server.StopAsync().Wait();
            System.Windows.Application.Current.Shutdown();
        };
        menu.Items.Add(miEnd);

        _notifyIcon.ContextMenuStrip = menu;

        _notifyIcon.MouseClick += (s, e) => {
            if (e.Button == System.Windows.Forms.MouseButtons.Left) {
                ShowWindow();
            }
        };
    }

    private void ShowWindow()
    {
        this.Show();
        this.WindowState = WindowState.Normal;
        this.Activate();
    }

    private void ForceQuit()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        Environment.Exit(0);
    }

    private void TitleBar_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (e.ChangedButton == System.Windows.Input.MouseButton.Left)
        {
            this.DragMove();
        }
    }

    private void BtnMinimize_Click(object sender, RoutedEventArgs e)
    {
        this.WindowState = WindowState.Minimized;
    }

    private void BtnClose_Click(object sender, RoutedEventArgs e)
    {
        this.Close(); // Kich hoat Window_Closing thong thuong, sau do de logic an tray tu lo
    }

    private void Window_StateChanged(object sender, EventArgs e)
    {
        if (this.WindowState == WindowState.Minimized)
        {
            this.Hide();
        }
    }

    private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        e.Cancel = true;
        this.WindowState = WindowState.Minimized;
        this.Hide();
    }

    private void TxtSaaS_LostFocus(object sender, RoutedEventArgs e)
    {
        SaveSaaSCredentials();
    }

    private async void BtnSaaSLogin_Click(object sender, RoutedEventArgs e)
    {
        SaveSaaSCredentials();
        if (string.IsNullOrEmpty(_config.SaaSUsername)) return;

        TxtSaaSStatus.Text = "Cloud Status: Logging in...";
        TxtSaaSStatus.Foreground = System.Windows.Media.Brushes.Orange;

        if (_server is WebSocketCommandServer wsServer)
        {
            await wsServer.ManualConnectAsync();
        }
        
        // Chờ và Check trạng thái Kết nối (Polling thông minh)
        _ = Task.Run(async () => {
            bool isConnected = false;
            for (int i = 0; i < 10; i++) // Check 10 lần, mỗi lần cách nhau 1s
            {
                await Task.Delay(1000); 
                isConnected = _server.IsRunning && _server.ConnectedClients > 0;
                
                if (isConnected)
                {
                    this.Dispatcher.Invoke(() => {
                        TxtSaaSStatus.Text = "Cloud Status: CONNECTED";
                        TxtSaaSStatus.Foreground = System.Windows.Media.Brushes.LimeGreen;
                        
                        AuthInputStack.Visibility = Visibility.Collapsed;
                        SaaSProfileStack.Visibility = Visibility.Visible;
                        TxtSaaSUserDisplay.Text = $"👤 Đang điều hành: {_config.SaaSUsername.ToUpper()}";
                        
                        // QUÉT DUY NHẤT 1 LẦN ĐỂ BÁO CÁO LÊN DASHBOARD
                        if (_server is WebSocketCommandServer wsServer) {
                            _ = Task.Run(() => wsServer.SingleScanAndReportAsync()); 
                        }
                    });
                    break; 
                }
            }

            if (!isConnected)
            {
                this.Dispatcher.Invoke(() => {
                    TxtSaaSStatus.Text = "Cloud Status: Failed/Retrying";
                    TxtSaaSStatus.Foreground = System.Windows.Media.Brushes.Crimson;
                });
            }
        });
    }

    private void logout_Click(object sender, RoutedEventArgs e)
    {
        SaaSProfileStack.Visibility = Visibility.Collapsed;
        AuthInputStack.Visibility = Visibility.Visible;
        TxtSaaSStatus.Text = "Cloud Status: Disconnected";
        TxtSaaSStatus.Foreground = System.Windows.Media.Brushes.Gray;
        _server.StopAsync(); // Ngắt kết nối Cloud
    }

    private void SaveSaaSCredentials()
    {
        _config.SaaSUsername = TxtSaaSUser.Text.Trim();
        _config.SaaSPassword = TxtSaaSPass.Password.Trim();
        ConfigManager.Save(_config);
    }

    private bool IsAutoStartEnabled()
    {
        using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKeyName, false);
        return key?.GetValue(AppName) != null;
    }

    private void SetAutoStart(bool enable)
    {
        using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKeyName, true);
        if (enable)
        {
            string path = System.Reflection.Assembly.GetExecutingAssembly().Location.Replace(".dll", ".exe");
            key?.SetValue(AppName, $"\"{path}\" -hidden");
        }
        else
        {
            key?.DeleteValue(AppName, false);
        }
    }

    private void ChkAutoStart_Checked(object sender, RoutedEventArgs e)
    {
        if (!this.IsLoaded) return;
        SetAutoStart(ChkAutoStart.IsChecked == true);
    }

    private void ChkAutoLaunch_Checked(object sender, RoutedEventArgs e)
    {
        if (!this.IsLoaded) return;
        _config.AutoLaunchEnabled = ChkAutoLaunch.IsChecked == true;
        ConfigManager.Save(_config);
    }

    private async void BtnSelectLaunch_Click(object sender, RoutedEventArgs e)
    {
        ModalOverlay.Visibility = Visibility.Visible;
        SpLdList.Children.Clear();
        SpLdList.Children.Add(new System.Windows.Controls.TextBlock { Text = "Reading from ldconsole.exe...", Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(120, 120, 120)), HorizontalAlignment = System.Windows.HorizontalAlignment.Center, Margin = new Thickness(0,10,0,0) });

        var selected = _config.AutoLaunchIndexes.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList();

        string ldConsolePath = System.IO.Path.Combine(_config.LdPlayerPath, "ldconsole.exe");
        if (!System.IO.File.Exists(ldConsolePath)) {
            SpLdList.Children.Clear();
            SpLdList.Children.Add(new System.Windows.Controls.TextBlock { Text = "ldconsole.exe not found. Setup LD path in config.", Foreground = System.Windows.Media.Brushes.Red, TextWrapping = TextWrapping.Wrap });
            return;
        }

        await Task.Run(() => {
            try {
                var psi = new System.Diagnostics.ProcessStartInfo {
                    FileName = ldConsolePath,
                    Arguments = "list2",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var proc = System.Diagnostics.Process.Start(psi);
                string output = proc?.StandardOutput.ReadToEnd() ?? "";
                
                System.Windows.Application.Current.Dispatcher.Invoke(() => {
                    SpLdList.Children.Clear();
                    var lines = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    foreach(var line in lines) {
                        var parts = line.Split(',');
                        if (parts.Length > 1) {
                            string idx = parts[0];
                            string name = parts[1];
                            
                            if (idx == "99999" || idx == "-1") continue;

                            var cb = new System.Windows.Controls.CheckBox {
                                Content = $"[{idx}] {name}",
                                Foreground = System.Windows.Media.Brushes.White,
                                Margin = new Thickness(5, 5, 0, 5),
                                Tag = idx,
                                Style = (Style)FindResource("ToggleSwitchStyle"),
                                IsChecked = selected.Contains(idx)
                            };
                            SpLdList.Children.Add(cb);
                        }
                    }
                    if (SpLdList.Children.Count == 0) {
                        SpLdList.Children.Add(new System.Windows.Controls.TextBlock { Text = "No instances configured in LDPlayer.", Foreground = System.Windows.Media.Brushes.Gray, HorizontalAlignment = System.Windows.HorizontalAlignment.Center });
                    }
                });
            } catch { }
        });
    }

    private void BtnModalCancel_Click(object sender, RoutedEventArgs e)
    {
        ModalOverlay.Visibility = Visibility.Collapsed;
    }

    private void BtnModalSave_Click(object sender, RoutedEventArgs e)
    {
        var selected = new System.Collections.Generic.List<string>();
        foreach (var child in SpLdList.Children)
        {
            if (child is System.Windows.Controls.CheckBox cb && cb.IsChecked == true && cb.Tag != null)
            {
                selected.Add(cb.Tag.ToString()!);
            }
        }
        
        _config.AutoLaunchIndexes = string.Join(",", selected);
        ConfigManager.Save(_config);
        
        TxtLaunchDisplay.Text = selected.Count == 0 ? "Selected: None" : $"Selected: {_config.AutoLaunchIndexes}";
        ModalOverlay.Visibility = Visibility.Collapsed;
    }

    private async Task ExecuteAutoLaunchAsync(string indexes)
    {
        TxtStatus.Text = $"Booting LD Instances: {indexes}...";
        await Task.Run(() => 
        {
            var parts = indexes.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var idx in parts)
            {
                if (int.TryParse(idx, out int index))
                {
                    try
                    {
                        var psi = new System.Diagnostics.ProcessStartInfo
                        {
                            FileName = System.IO.Path.Combine(_config.LdPlayerPath, "ldconsole.exe"),
                            Arguments = $"launch --index {index}",
                            UseShellExecute = false,
                            CreateNoWindow = true
                        };
                        System.Diagnostics.Process.Start(psi);
                        System.Threading.Thread.Sleep(2000); // 2-second delay giua cac LD de tranh tac nghen CPU
                    }
                    catch { }
                }
            }
        });
        TxtStatus.Text = "Finished Boot Sequence. Ready.";
    }

    private async Task AutoScanAsync()
    {
        while (true)
        {
            try {
                var list = await _discovery.ScanInstancesAsync();
                _registry.Update(list);
                
                this.Dispatcher.Invoke(() => {
                    _instances.Clear();
                    foreach (var inst in list) _instances.Add(inst);
                    TxtStatus.Text = $"Ready - {list.Count} LDPlayer Found";
                    
                    // BẮT ĐẦU QUAY MÀN HÌNH TẤT CẢ
                    StartGlobalCapture(list);
                });
            } catch { }

            await Task.Delay(5000); // Quét lại mỗi 5s
        }
    }

    private class MacMenuRenderer : System.Windows.Forms.ToolStripProfessionalRenderer
    {
        public MacMenuRenderer() : base(new MacColorTable()) { }
        protected override void OnRenderItemText(System.Windows.Forms.ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = System.Drawing.Color.FromArgb(50, 50, 50); // Dark Gray Text
            base.OnRenderItemText(e);
        }
    }

    private class MacColorTable : System.Windows.Forms.ProfessionalColorTable
    {
        public override System.Drawing.Color ToolStripBorder => System.Drawing.Color.FromArgb(230, 230, 230); // Very subtle pale border
        public override System.Drawing.Color MenuItemSelected => System.Drawing.Color.FromArgb(240, 240, 240); // Soft Light Gray highlight on Hover
        public override System.Drawing.Color MenuItemBorder => System.Drawing.Color.Transparent; // No box around selected item
        public override System.Drawing.Color MenuBorder => System.Drawing.Color.FromArgb(230, 230, 230);
        public override System.Drawing.Color ToolStripDropDownBackground => System.Drawing.Color.White;
        public override System.Drawing.Color SeparatorDark => System.Drawing.Color.FromArgb(240, 240, 240);
        public override System.Drawing.Color SeparatorLight => System.Drawing.Color.Transparent;
    }
}
