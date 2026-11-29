using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Sift.Models;

namespace Sift.Core
{
    /// <summary>
    /// Opt-in local loopback automation server ("Let coding agents use Sift").
    /// Disabled by default; exposes tabs, open, text, close endpoints on 127.0.0.1:48723
    /// and notifies the UI when active so the user can Stop it at any time.
    /// </summary>
    public sealed class AgentControlServer : IDisposable
    {
        private readonly BrowserManager _manager;
        private readonly Func<string, Task<string>> _evalText;
        private readonly Action<string> _openTab;
        private readonly Action<string> _closeTab;
        private HttpListener _listener;
        private CancellationTokenSource _cts;

        public bool IsRunning { get; private set; }
        public event Action StatusChanged;

        public AgentControlServer(
            BrowserManager manager,
            Action<string> openTab,
            Action<string> closeTab,
            Func<string, Task<string>> evalText)
        {
            _manager = manager;
            _openTab = openTab;
            _closeTab = closeTab;
            _evalText = evalText;
        }

        public void SetEnabled(bool enabled)
        {
            if (enabled && !IsRunning) Start();
            else if (!enabled && IsRunning) Stop();
        }

        private void Start()
        {
            try
            {
                _cts = new CancellationTokenSource();
                _listener = new HttpListener();
                _listener.Prefixes.Add("http://127.0.0.1:48723/");
                _listener.Start();
                IsRunning = true;
                StatusChanged?.Invoke();
                Task.Run(() => AcceptLoop(_cts.Token));
            }
            catch
            {
                IsRunning = false;
            }
        }

        public void Stop()
        {
            IsRunning = false;
            try { _cts?.Cancel(); } catch { }
            try { _listener?.Stop(); _listener?.Close(); } catch { }
            _listener = null;
            StatusChanged?.Invoke();
        }

        private async Task AcceptLoop(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested && _listener != null)
            {
                try
                {
                    var ctx = await _listener.GetContextAsync();
                    _ = Task.Run(() => HandleRequestAsync(ctx));
                }
                catch
                {
                    if (ct.IsCancellationRequested) break;
                }
            }
        }

        private async Task HandleRequestAsync(HttpListenerContext ctx)
        {
            try
            {
                string path = ctx.Request.Url.AbsolutePath.Trim('/').ToLowerInvariant();
                object payload;

                if (path == "tabs")
                {
                    payload = _manager.CurrentTabs
                        .Where(t => !t.IsPrivate)
                        .Select(t => new { id = t.Id, title = t.DisplayTitle, url = t.Url })
                        .ToList();
                }
                else if (path == "open")
                {
                    string url = ctx.Request.QueryString["url"] ?? "";
                    _openTab(url);
                    payload = new { ok = true, url };
                }
                else if (path == "text")
                {
                    string id = ctx.Request.QueryString["id"] ?? _manager.ActiveTab?.Id;
                    string text = await _evalText(id);
                    payload = new { ok = true, id, text };
                }
                else if (path == "close")
                {
                    string id = ctx.Request.QueryString["id"] ?? _manager.ActiveTab?.Id;
                    _closeTab(id);
                    payload = new { ok = true, id };
                }
                else
                {
                    payload = new { name = "Sift Agent Control", endpoints = new[] { "/tabs", "/open?url=...", "/text?id=...", "/close?id=..." } };
                }

                byte[] bytes = Encoding.UTF8.GetBytes(JsonStore.CreateSerializer().Serialize(payload));
                ctx.Response.ContentType = "application/json; charset=utf-8";
                ctx.Response.ContentLength64 = bytes.Length;
                await ctx.Response.OutputStream.WriteAsync(bytes, 0, bytes.Length);
                ctx.Response.Close();
            }
            catch
            {
                try { ctx.Response.StatusCode = 500; ctx.Response.Close(); } catch { }
            }
        }

        public void Dispose() => Stop();
    }
}
