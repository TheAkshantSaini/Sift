using System;
using System.Collections.Generic;
using Sift.Models;

namespace Sift.Core
{
    /// <summary>
    /// Per-site user CSS rules ("Your own style for a site"), stored locally
    /// in site-styles.json and injected before first paint.
    /// </summary>
    public sealed class SiteStylesManager
    {
        private Dictionary<string, string> _byHost = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public event Action Changed;

        public void Load()
        {
            var raw = JsonStore.Read("site-styles.json", () => new Dictionary<string, string>());
            _byHost = new Dictionary<string, string>(raw, StringComparer.OrdinalIgnoreCase);
        }

        private void Save()
        {
            JsonStore.Write("site-styles.json", _byHost);
            Changed?.Invoke();
        }

        public Dictionary<string, string> All() => new Dictionary<string, string>(_byHost, StringComparer.OrdinalIgnoreCase);

        public string GetCss(string host)
        {
            if (string.IsNullOrWhiteSpace(host)) return "";
            return _byHost.TryGetValue(host, out var css) ? css : "";
        }

        public void SetCss(string host, string css)
        {
            if (string.IsNullOrWhiteSpace(host)) return;
            string clean = (css ?? "").Trim();
            if (string.IsNullOrEmpty(clean)) _byHost.Remove(host);
            else _byHost[host] = clean;
            Save();
        }

        public string GetPrePaintScript()
        {
            string mapJson = JsonStore.CreateSerializer().Serialize(_byHost);
            return @"
(function(){
  'use strict';
  if (window.__siftSiteStylesInstalled) return;
  window.__siftSiteStylesInstalled = true;
  var map = " + mapJson + @";
  function currentHost() {
    var h = (location.hostname || '').toLowerCase();
    return h.indexOf('www.') === 0 && h.split('.').length > 2 ? h.slice(4) : h;
  }
  window.__siftApplySiteStyle = function(cssText) {
    var s = document.getElementById('sift-site-style');
    if (!cssText) { if (s) s.remove(); return; }
    if (!s) {
      s = document.createElement('style');
      s.id = 'sift-site-style';
      (document.head || document.documentElement).appendChild(s);
    }
    s.textContent = cssText;
  };
  var initial = map[currentHost()];
  if (initial) window.__siftApplySiteStyle(initial);
})();";
        }
    }
}
