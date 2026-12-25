using System.Text;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace AiLearning;

/// <summary>
/// La fenêtre de l'atelier. Son contenu est la page de <c>web/</c>, servie en mémoire sous <see cref="Origin"/> : aucun port n'est ouvert. Le calcul est un autre
/// programme, sans fenêtre : fermer celle-ci ne l'arrête pas, la rouvrir s'y rebranche.
/// </summary>
public sealed class Workshop : Form
{
    private const string Origin = "https://atelier.invalid/";
    private readonly WebView2 _view = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(11, 11, 11) };
    private readonly string _root, _query;
    private readonly string? _check, _script;
    private readonly int _seconds;
    private readonly Library _library;
    private readonly Launcher _launcher;
    private readonly List<string> _errors = [];
    public bool Failed { get; private set; }

    public Workshop(string root, string query, string? check, string? script = null, int seconds = 9)
    {
        (_root, _query, _check, _script, _seconds) = (root, query, check, script, seconds);
        _library = new Library(root);
        _launcher = new Launcher(root);
        Text = "Atelier IA — RacingGame";
        BackColor = Color.FromArgb(11, 11, 11);
        AutoScaleMode = AutoScaleMode.Dpi;
        MinimumSize = new Size(1000, 640);
        ClientSize = new Size(1720, 980);
        StartPosition = check is null ? FormStartPosition.CenterScreen : FormStartPosition.Manual;
        if (check is null) WindowState = FormWindowState.Maximized;
        else { Location = new Point(-6000, 0); ShowInTaskbar = false; }
        Controls.Add(_view);
        Load += async (_, _) =>
        {
            try { await Open(); }
            catch (Exception ex) when (ex is WebView2RuntimeNotFoundException or InvalidOperationException or System.Runtime.InteropServices.COMException)
            {
                Failed = true;
                if (_check is null) MessageBox.Show(this, $"L'affichage n'a pas pu démarrer (composant Microsoft Edge WebView2) : {ex.Message}", Text);
                Close();
            }
        };
    }

    private async Task Open()
    {
        string profile = Path.Combine(_root, "artifacts", "atelier-ia", _check is null ? "affichage" : "controle");
        await _view.EnsureCoreWebView2Async(await CoreWebView2Environment.CreateAsync(userDataFolder: profile));
        CoreWebView2 core = _view.CoreWebView2;
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.AddWebResourceRequestedFilter(Origin + "*", CoreWebView2WebResourceContext.All);
        core.WebResourceRequested += Answer;
        // La page n'a rien à chercher ailleurs.
        core.NavigationStarting += (_, e) => e.Cancel = !e.Uri.StartsWith(Origin, StringComparison.Ordinal);
        core.NewWindowRequested += (_, e) => e.Handled = true;
        if (_check is not null)
        {
            core.WebMessageReceived += (_, e) => _errors.Add(e.TryGetWebMessageAsString());
            await core.AddScriptToExecuteOnDocumentCreatedAsync("addEventListener('error', e => chrome.webview.postMessage(`${e.message} ${e.filename}:${e.lineno}`)); addEventListener('unhandledrejection', e => chrome.webview.postMessage(`${e.reason?.stack ?? e.reason}`));");
        }
        core.Navigate(Origin + _query);
        if (_check is not null) await Check(core, _check);
    }

    private async Task Check(CoreWebView2 core, string directory)
    {
        if (_script is not null)
        {
            await Task.Delay(4000);
            await core.ExecuteScriptAsync(_script);
        }
        await Task.Delay(1000 * _seconds);
        Directory.CreateDirectory(directory);
        using (FileStream image = File.Create(Path.Combine(directory, "atelier.png"))) await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, image);
        File.WriteAllLines(Path.Combine(directory, "erreurs.txt"), _errors);
        Failed = _errors.Count > 0;
        Close();
    }

    private async void Answer(object? sender, CoreWebView2WebResourceRequestedEventArgs e)
    {
        CoreWebView2Deferral deferral = e.GetDeferral();
        CoreWebView2Environment environment = _view.CoreWebView2.Environment;
        try
        {
            string path = Uri.UnescapeDataString(new Uri(e.Request.Uri).AbsolutePath).Trim('/'), method = e.Request.Method;
            string body = "";
            if (method == "POST" && e.Request.Content is { } content) { using StreamReader reader = new(content, Encoding.UTF8); body = await reader.ReadToEndAsync(); }
            // Hors du fil de la fenêtre : lire des dizaines de relevés la figerait.
            (string type, byte[] bytes)? found = await Task.Run(() => Respond(method, path, body));
            e.Response = found is { } f
                ? environment.CreateWebResourceResponse(new MemoryStream(f.bytes), 200, "OK", $"Content-Type: {f.type}\nCache-Control: no-store")
                : environment.CreateWebResourceResponse(null, 404, "Not Found", "");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or KeyNotFoundException or System.ComponentModel.Win32Exception)
        {
            e.Response = environment.CreateWebResourceResponse(new MemoryStream(Encoding.UTF8.GetBytes(ex.Message)), 500, "Error", "Content-Type: text/plain; charset=utf-8");
        }
        finally { deferral.Complete(); }
    }

    private (string, byte[])? Respond(string method, string path, string body)
    {
        const string Json = "application/json; charset=utf-8";
        string[] parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts is ["api", "start"] && method == "POST")
            return (Json, JsonSerializer.SerializeToUtf8Bytes(new { error = _launcher.Start(JsonDocument.Parse(body).RootElement) }));
        if (parts is ["api", "stop"] && method == "POST")
            return (Json, JsonSerializer.SerializeToUtf8Bytes(new { error = _launcher.Stop(JsonDocument.Parse(body).RootElement) }));
        if (method != "GET") return null;
        byte[]? found = parts switch
        {
            ["api", "board"] => JsonSerializer.SerializeToUtf8Bytes(_library.Board(_launcher.Preparing)),
            ["api", "session", var id] => _library.Session(id) is { } session ? JsonSerializer.SerializeToUtf8Bytes(session) : null,
            ["api", "live", var id] => _library.Live(id),
            ["api", "file", var id, var name] => _library.File(id, name),
            _ => null,
        };
        if (found is not null) return (Json, found);
        return parts.FirstOrDefault() == "api" ? null : Page(parts);
    }

    private (string, byte[])? Page(string[] parts)
    {
        string name = parts.Length == 0 ? "index.html" : parts.Length == 1 ? parts[0] : "";
        string file = Path.Combine(_root, "tools", "ai_learning", "web", name);
        if (name.Length == 0 || name.IndexOfAny(['\\', ':']) >= 0 || !File.Exists(file)) return null;
        string type = Path.GetExtension(name) switch { ".html" => "text/html", ".js" => "text/javascript", ".css" => "text/css", _ => "application/octet-stream" };
        return ($"{type}; charset=utf-8", File.ReadAllBytes(file));
    }
}
