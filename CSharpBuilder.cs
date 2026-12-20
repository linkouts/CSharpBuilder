using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

static class Program
{
    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainForm());
    }
}

class MainForm : Form
{
    readonly TextBox txtProject;
    readonly TextBox txtOutput;
    readonly TextBox txtLog;
    readonly ProgressBar progress;
    readonly Button btnScan;
    readonly Button btnSelect;
    readonly Button btnBuild;
    readonly Button btnPublish;
    readonly Button btnOutput;

    public MainForm()
    {
        Text = "C# 简易编译器";
        Size = new Size(740, 560);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9f);
        AllowDrop = true;

        // 拖放事件
        DragEnter += MainForm_DragEnter;
        DragDrop += MainForm_DragDrop;

        // 项目路径
        Controls.Add(new Label { Text = "项目文件:", Location = new Point(12, 15), AutoSize = true });
        txtProject = new TextBox { Location = new Point(90, 12), Width = 500 };
        Controls.Add(txtProject);

        btnScan = new Button { Text = "搜索当前文件夹", Location = new Point(600, 10), Width = 110 };
        btnScan.Click += (s, e) => ScanProjects();
        Controls.Add(btnScan);

        btnSelect = new Button { Text = "手动选择...", Location = new Point(600, 42), Width = 110 };
        btnSelect.Click += (s, e) =>
        {
            using var ofd = new OpenFileDialog
            {
                Filter = "C# 项目|*.csproj;*.sln|所有文件|*.*",
                Title = "选择要编译的项目"
            };
            if (ofd.ShowDialog() == DialogResult.OK)
                txtProject.Text = ofd.FileName;
        };
        Controls.Add(btnSelect);

        // 输出目录
        Controls.Add(new Label { Text = "输出目录:", Location = new Point(12, 48), AutoSize = true });
        txtOutput = new TextBox { Location = new Point(90, 45), Width = 500 };
        Controls.Add(txtOutput);

        btnOutput = new Button { Text = "选择目录...", Location = new Point(600, 74), Width = 110 };
        btnOutput.Click += (s, e) =>
        {
            using var fbd = new FolderBrowserDialog { Description = "选择编译输出目录" };
            if (fbd.ShowDialog() == DialogResult.OK)
                txtOutput.Text = fbd.SelectedPath;
        };
        Controls.Add(btnOutput);

        // 普通编译按钮
        btnBuild = new Button
        {
            Text = "普通编译",
            Location = new Point(12, 90),
            Width = 120,
            Height = 34,
            BackColor = Color.FromArgb(0, 120, 215),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        btnBuild.Click += async (s, e) => await BuildAsync(singleFile: false);
        Controls.Add(btnBuild);

        // 单文件发布按钮
        btnPublish = new Button
        {
            Text = "编译成单文件",
            Location = new Point(145, 90),
            Width = 130,
            Height = 34,
            BackColor = Color.FromArgb(16, 124, 16),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        btnPublish.Click += async (s, e) => await BuildAsync(singleFile: true);
        Controls.Add(btnPublish);

        // 进度条
        progress = new ProgressBar
        {
            Location = new Point(290, 96),
            Width = 420,
            Height = 22,
            Style = ProgressBarStyle.Marquee,
            MarqueeAnimationSpeed = 30,
            Visible = false
        };
        Controls.Add(progress);

        // 日志
        txtLog = new TextBox
        {
            Location = new Point(12, 140),
            Width = 700,
            Height = 360,
            Multiline = true,
            ScrollBars = ScrollBars.Both,
            ReadOnly = true,
            BackColor = Color.Black,
            ForeColor = Color.Lime,
            Font = new Font("Consolas", 9f)
        };
        Controls.Add(txtLog);

        Log("提示：可以直接把 .csproj 或 .sln 文件拖到本窗口上。");
    }

    // ========== 拖放支持 ==========
    private void MainForm_DragEnter(object? sender, DragEventArgs e)
    {
        if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop))
            e.Effect = DragDropEffects.Copy;
        else
            e.Effect = DragDropEffects.None;
    }

    private void MainForm_DragDrop(object? sender, DragEventArgs e)
    {
        if (e.Data == null) return;

        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files || files.Length == 0)
            return;

        string file = files[0];
        string ext = Path.GetExtension(file).ToLowerInvariant();

        if (ext == ".csproj" || ext == ".sln")
        {
            txtProject.Text = file;
            Log("已拖入项目：" + file);
        }
        else
        {
            MessageBox.Show("请拖入 .csproj 或 .sln 文件", "提示");
        }
    }

    // ========== 搜索当前文件夹 ==========
    void ScanProjects()
    {
        string dir = Environment.CurrentDirectory;
        var files = Directory.GetFiles(dir, "*.csproj", SearchOption.AllDirectories)
            .Concat(Directory.GetFiles(dir, "*.sln", SearchOption.AllDirectories))
            .OrderBy(f => f)
            .ToArray();

        if (files.Length == 0)
        {
            MessageBox.Show("当前文件夹及子文件夹没有找到 .csproj 或 .sln 文件", "提示");
            return;
        }

        if (files.Length == 1)
        {
            txtProject.Text = files[0];
            Log("已自动选择: " + files[0]);
            return;
        }

        using var dlg = new Form
        {
            Text = "选择项目",
            Size = new Size(600, 400),
            StartPosition = FormStartPosition.CenterParent
        };

        var list = new ListBox { Dock = DockStyle.Fill };
        list.Items.AddRange(files);
        dlg.Controls.Add(list);

        var ok = new Button { Text = "确定", Dock = DockStyle.Bottom, Height = 36 };
        ok.Click += (s, e) =>
        {
            if (list.SelectedItem is string selected)
            {
                txtProject.Text = selected;
                dlg.DialogResult = DialogResult.OK;
            }
        };
        dlg.Controls.Add(ok);

        if (dlg.ShowDialog() == DialogResult.OK)
            Log("已选择: " + txtProject.Text);
    }

    // ========== 编译 / 发布 ==========
    async Task BuildAsync(bool singleFile)
    {
        string project = txtProject.Text.Trim();
        if (string.IsNullOrEmpty(project) || !File.Exists(project))
        {
            MessageBox.Show("请先选择有效的项目文件（可直接拖入）", "错误");
            return;
        }

        btnBuild.Enabled = false;
        btnPublish.Enabled = false;
        progress.Visible = true;
        txtLog.Clear();

        string mode = singleFile ? "单文件发布" : "普通编译";
        Log($"开始{mode}：{project}");

        string? projectDir = Path.GetDirectoryName(project);
        string outDir = string.IsNullOrWhiteSpace(txtOutput.Text)
            ? Path.Combine(projectDir ?? ".", "publish")
            : txtOutput.Text.Trim();

        string args;
        if (singleFile)
        {
            Directory.CreateDirectory(outDir);

            args = $"publish \"{project}\" -c Release -r win-x64 --self-contained false " +
                   $"-p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true " +
                   $"-p:DebugType=none -o \"{outDir}\"";
        }
        else
        {
            args = $"build \"{project}\" -c Release --nologo";
            if (!string.IsNullOrWhiteSpace(txtOutput.Text))
            {
                Directory.CreateDirectory(outDir);
                args += $" -o \"{outDir}\"";
            }
        }

        var psi = new ProcessStartInfo
        {
            FileName = "dotnet",
            Arguments = args,
            WorkingDirectory = projectDir ?? Environment.CurrentDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        try
        {
            using var p = new Process { StartInfo = psi, EnableRaisingEvents = true };

            p.OutputDataReceived += (s, e) =>
            {
                if (e.Data != null)
                    BeginInvoke(() => Log(e.Data));
            };
            p.ErrorDataReceived += (s, e) =>
            {
                if (e.Data != null)
                    BeginInvoke(() => Log("[ERR] " + e.Data));
            };

            p.Start();
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();

            await p.WaitForExitAsync();

            if (p.ExitCode == 0)
            {
                Log($"\n===== {mode}成功 =====");
                if (singleFile)
                    Log($"输出目录：{outDir}");
            }
            else
            {
                Log($"\n===== {mode}失败 (ExitCode: {p.ExitCode}) =====");
            }
        }
        catch (Exception ex)
        {
            Log("启动失败: " + ex.Message);
            MessageBox.Show("找不到 dotnet 命令，请确认已安装 .NET SDK 并加入 PATH", "错误");
        }
        finally
        {
            progress.Visible = false;
            btnBuild.Enabled = true;
            btnPublish.Enabled = true;
        }
    }

    void Log(string msg)
    {
        txtLog.AppendText(msg + Environment.NewLine);
        txtLog.SelectionStart = txtLog.TextLength;
        txtLog.ScrollToCaret();
    }
}