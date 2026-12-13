using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace WarpartyKoreanLauncher
{
    internal sealed class MainForm : Form
    {
        private readonly TextBox _pathBox = new TextBox { ReadOnly = true, Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top };
        private readonly Button _browseBtn = new Button { Text = "찾아보기…", AutoSize = true };
        private readonly Label _statusLabel = new Label { AutoSize = true, Font = new Font("Malgun Gothic", 10f, FontStyle.Bold) };
        private readonly CheckBox _switchKo = new CheckBox { Text = "설치 후 첫 실행 때 게임 언어를 한국어로 설정", Checked = true, AutoSize = true };
        private readonly Button _installBtn = new Button { Text = "한글패치 설치", Width = 150, Height = 36 };
        private readonly Button _uninstallBtn = new Button { Text = "패치 제거 (원상복구)", Width = 150, Height = 36 };
        private readonly Button _playBtn = new Button { Text = "게임 실행", Width = 150, Height = 36, Font = new Font("Malgun Gothic", 10f, FontStyle.Bold) };
        private readonly LinkLabel _logLink = new LinkLabel { Text = "게임 로그 열기", AutoSize = true };
        private readonly LinkLabel _overrideLink = new LinkLabel { Text = "보정 번역 파일 열기", AutoSize = true };
        private readonly TextBox _logBox = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill };

        private readonly string[] _args;
        private string _gameDir;

        private static string SettingsDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WarpartyKoreanLauncher");
        private static string SettingsFile => Path.Combine(SettingsDir, "gamedir.txt");

        public MainForm(string[] args)
        {
            _args = args ?? new string[0];
            Text = "Warparty 한글패치 런처 v" + PatchInstaller.PatchVersion;
            Font = new Font("Malgun Gothic", 9f);
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(620, 430);
            MinimumSize = new Size(560, 400);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 6 };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            layout.Controls.Add(new Label { Text = "게임 폴더", AutoSize = true });
            var pathRow = new TableLayoutPanel { ColumnCount = 2, Dock = DockStyle.Top, AutoSize = true };
            pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _pathBox.Dock = DockStyle.Fill;
            pathRow.Controls.Add(_pathBox, 0, 0);
            pathRow.Controls.Add(_browseBtn, 1, 0);
            layout.Controls.Add(pathRow);

            var statusRow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(0, 8, 0, 4) };
            statusRow.Controls.Add(new Label { Text = "상태:", AutoSize = true, Font = _statusLabel.Font });
            statusRow.Controls.Add(_statusLabel);
            layout.Controls.Add(statusRow);

            layout.Controls.Add(_switchKo);

            var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(0, 6, 0, 6) };
            buttons.Controls.AddRange(new Control[] { _installBtn, _uninstallBtn, _playBtn, _logLink, _overrideLink });
            _logLink.Margin = new Padding(8, 12, 0, 0);
            _overrideLink.Margin = new Padding(8, 12, 0, 0);
            layout.Controls.Add(buttons);

            layout.Controls.Add(_logBox);
            Controls.Add(layout);

            _browseBtn.Click += (s, e) => Browse();
            _installBtn.Click += (s, e) => RunGuarded(() => Installer().Install(_switchKo.Checked), "--install");
            _uninstallBtn.Click += (s, e) =>
            {
                if (MessageBox.Show(this, "한글패치를 제거하고 게임을 원래 상태로 되돌릴까요?", Text,
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                    RunGuarded(() => Installer().Uninstall(), "--uninstall");
            };
            _playBtn.Click += (s, e) => Play();
            _logLink.LinkClicked += (s, e) => OpenFile(PatchInstaller.LogRel);
            _overrideLink.LinkClicked += (s, e) => OpenFile(PatchInstaller.OverrideRel);

            Load += (s, e) => Init();
        }

        private PatchInstaller Installer() => new PatchInstaller(_gameDir, Log);

        private void Init()
        {
            string saved = null;
            try { if (File.Exists(SettingsFile)) saved = File.ReadAllText(SettingsFile).Trim(); } catch { }
            string arg = ArgValue("--gamedir");
            _gameDir = new[] { arg, saved }.FirstOrDefault(GameLocator.IsGameDir) ?? GameLocator.FindGameDir();
            if (_gameDir != null) Log("게임 폴더: " + _gameDir);
            else Log("Warparty 설치 폴더를 찾지 못했습니다. [찾아보기]로 warparty.exe 가 있는 폴더를 골라 주세요.");
            SaveGameDir();
            RefreshState();

            // 관리자 권한으로 다시 실행된 경우 요청받은 작업을 이어서 수행
            if (_gameDir != null && _args.Contains("--install")) RunGuarded(() => Installer().Install(!_args.Contains("--no-switch")), null);
            if (_gameDir != null && _args.Contains("--uninstall")) RunGuarded(() => Installer().Uninstall(), null);
        }

        private string ArgValue(string name)
        {
            int i = Array.IndexOf(_args, name);
            return i >= 0 && i + 1 < _args.Length ? _args[i + 1] : null;
        }

        private void Browse()
        {
            using (var dlg = new OpenFileDialog { Title = "warparty.exe 를 선택하세요", Filter = "warparty.exe|warparty.exe|실행 파일|*.exe", FileName = "warparty.exe" })
            {
                if (_gameDir != null) dlg.InitialDirectory = _gameDir;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                string dir = Path.GetDirectoryName(dlg.FileName);
                if (!GameLocator.IsGameDir(dir))
                {
                    MessageBox.Show(this, "Warparty 게임 폴더가 아닙니다. (warparty.exe 와 warparty_Data 폴더가 있어야 합니다)", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                _gameDir = dir;
                Log("게임 폴더: " + _gameDir);
                SaveGameDir();
                RefreshState();
            }
        }

        private void SaveGameDir()
        {
            _pathBox.Text = _gameDir ?? "(찾지 못함)";
            if (_gameDir == null) return;
            try { Directory.CreateDirectory(SettingsDir); File.WriteAllText(SettingsFile, _gameDir); } catch { }
        }

        private void RefreshState()
        {
            bool hasGame = _gameDir != null;
            _installBtn.Enabled = _uninstallBtn.Enabled = _playBtn.Enabled = hasGame;
            if (!hasGame) { SetStatus("게임 폴더 없음", Color.Gray); return; }

            switch (Installer().GetState())
            {
                case PatchState.NotInstalled:
                    SetStatus("미설치", Color.DimGray);
                    _installBtn.Text = "한글패치 설치";
                    _uninstallBtn.Enabled = false;
                    break;
                case PatchState.Installed:
                    SetStatus("설치됨 (v" + PatchInstaller.PatchVersion + ")", Color.ForestGreen);
                    _installBtn.Text = "다시 설치";
                    break;
                case PatchState.Outdated:
                    SetStatus("업데이트 필요 (설치된 버전 v" + Installer().InstalledVersion + ")", Color.DarkOrange);
                    _installBtn.Text = "업데이트";
                    break;
                case PatchState.Broken:
                    SetStatus("손상됨 - 다시 설치하세요", Color.Firebrick);
                    _installBtn.Text = "다시 설치";
                    break;
            }
        }

        private void SetStatus(string text, Color color)
        {
            _statusLabel.Text = text;
            _statusLabel.ForeColor = color;
        }

        private void RunGuarded(Action action, string elevateArg)
        {
            if (_gameDir == null) return;
            UseWaitCursor = true;
            try
            {
                action();
            }
            catch (UnauthorizedAccessException ex) when (elevateArg != null)
            {
                Log("권한 오류: " + ex.Message);
                if (MessageBox.Show(this, "게임 폴더에 쓸 권한이 없습니다. 관리자 권한으로 다시 실행할까요?", Text,
                        MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
                    RestartElevated(elevateArg);
            }
            catch (Exception ex)
            {
                Log("오류: " + ex.Message);
                MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                UseWaitCursor = false;
                RefreshState();
            }
        }

        private void RestartElevated(string actionArg)
        {
            string args = actionArg + " --gamedir \"" + _gameDir + "\"" + (_switchKo.Checked ? "" : " --no-switch");
            try
            {
                Process.Start(new ProcessStartInfo(Application.ExecutablePath, args) { UseShellExecute = true, Verb = "runas" });
                Close();
            }
            catch (Win32Exception) { Log("관리자 권한 실행이 취소되었습니다."); }
        }

        private void Play()
        {
            var installer = Installer();
            PatchState state = installer.GetState();
            if (state != PatchState.Installed)
            {
                DialogResult r = MessageBox.Show(this,
                    state == PatchState.NotInstalled ? "한글패치가 설치되어 있지 않습니다. 설치한 뒤 실행할까요?\n(아니요: 패치 없이 실행)"
                                                     : "한글패치를 먼저 업데이트/복구한 뒤 실행할까요?\n(아니요: 그대로 실행)",
                    Text, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (r == DialogResult.Cancel) return;
                if (r == DialogResult.Yes)
                {
                    RunGuarded(() => installer.Install(_switchKo.Checked), "--install");
                    if (installer.GetState() != PatchState.Installed) return;
                }
            }

            if (PatchInstaller.IsGameRunning()) { Log("게임이 이미 실행 중입니다."); return; }

            string appId = GameLocator.FindAppId(_gameDir);
            try
            {
                if (appId != null)
                {
                    Log("Steam 으로 게임 실행 (AppID " + appId + ")");
                    Process.Start(new ProcessStartInfo("steam://rungameid/" + appId) { UseShellExecute = true });
                }
                else
                {
                    Log("warparty.exe 직접 실행");
                    Process.Start(new ProcessStartInfo(Path.Combine(_gameDir, GameLocator.GameExe)) { WorkingDirectory = _gameDir, UseShellExecute = true });
                }
            }
            catch (Exception ex)
            {
                Log("실행 실패: " + ex.Message);
                MessageBox.Show(this, "게임을 실행하지 못했습니다: " + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OpenFile(string rel)
        {
            if (_gameDir == null) return;
            string path = Path.Combine(_gameDir, rel);
            if (!File.Exists(path)) { Log("파일이 아직 없습니다: " + rel + " (패치 설치 후 게임을 한 번 실행하면 생깁니다)"); return; }
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
            catch { Process.Start("notepad.exe", "\"" + path + "\""); }
        }

        private void Log(string line)
        {
            if (InvokeRequired) { BeginInvoke(new Action<string>(Log), line); return; }
            _logBox.AppendText("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + line + Environment.NewLine);
        }
    }
}
