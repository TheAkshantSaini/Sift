using System;
using System.Collections.Generic;
using System.Linq;
using Sift.Models;

namespace Sift.Core
{
    /// <summary>
    /// Hide Elements for good: per-site selector list injected before first paint,
    /// plus an interactive DOM picker overlay script.
    /// </summary>
    public sealed class CurtainHider
    {
        private Dictionary<string, List<VeilRule>> _byHost = new Dictionary<string, List<VeilRule>>(StringComparer.OrdinalIgnoreCase);

        public event Action Changed;

        public void Load()
        {
            var raw = JsonStore.Read("hidden.json", () => new Dictionary<string, List<VeilRule>>());
            _byHost = new Dictionary<string, List<VeilRule>>(raw, StringComparer.OrdinalIgnoreCase);
        }

        private void Save()
        {
            JsonStore.Write("hidden.json", _byHost);
            Changed?.Invoke();
        }

        public static string NormalizeHost(string rawUrl)
        {
            Uri uri;
            if (!Uri.TryCreate(rawUrl ?? "", UriKind.Absolute, out uri)) return "";
            return AddressParser.StripWww(uri.Host.ToLowerInvariant());
        }

        public List<VeilRule> GetRules(string host)
        {
            if (string.IsNullOrWhiteSpace(host)) return new List<VeilRule>();
            List<VeilRule> list;
            return _byHost.TryGetValue(host, out list) ? list.ToList() : new List<VeilRule>();
        }

        public void Hide(string host, VeilRule rule)
        {
            if (string.IsNullOrWhiteSpace(host) || rule == null || string.IsNullOrWhiteSpace(rule.Selector)) return;
            List<VeilRule> list;
            if (!_byHost.TryGetValue(host, out list))
            {
                list = new List<VeilRule>();
                _byHost[host] = list;
            }
            if (list.Any(r => r.Selector == rule.Selector)) return;
            list.Add(rule);
            Save();
        }

        public void Restore(string host, string selector)
        {
            if (string.IsNullOrWhiteSpace(host)) return;
            List<VeilRule> list;
            if (!_byHost.TryGetValue(host, out list)) return;
            int removed = list.RemoveAll(r => r.Selector == selector);
            if (list.Count == 0) _byHost.Remove(host);
            if (removed > 0) Save();
        }

        public VeilRule UndoLast(string host)
        {
            if (string.IsNullOrWhiteSpace(host)) return null;
            List<VeilRule> list;
            if (!_byHost.TryGetValue(host, out list) || list.Count == 0) return null;
            var last = list[list.Count - 1];
            list.RemoveAt(list.Count - 1);
            if (list.Count == 0) _byHost.Remove(host);
            Save();
            return last;
        }

        public void RestoreAll(string host)
        {
            if (string.IsNullOrWhiteSpace(host)) return;
            if (_byHost.Remove(host)) Save();
        }

        public string BuildCss(string host, string sparedSelector = null)
        {
            var rules = GetRules(host);
            if (rules.Count == 0) return "";
            var lines = new List<string>();
            foreach (var r in rules)
            {
                if (sparedSelector != null && r.Selector == sparedSelector) continue;
                lines.Add($":is({r.Selector}):not(#sift-v):not(#sift-v):not(#sift-v){{display:none!important;}}");
            }
            return string.Join("\n", lines);
        }

        public string GetPrePaintScript()
        {
            string mapJson = JsonStore.CreateSerializer().Serialize(
                _byHost.ToDictionary(kv => kv.Key, kv => BuildCss(kv.Key), StringComparer.OrdinalIgnoreCase));
            return @"
(function(){
  'use strict';
  if (window.__siftCurtainInstalled) return;
  window.__siftCurtainInstalled = true;
  var map = " + mapJson + @";
  function currentHost() {
    var h = (location.hostname || '').toLowerCase();
    return h.indexOf('www.') === 0 && h.split('.').length > 2 ? h.slice(4) : h;
  }
  window.__siftApplyCurtainCss = function(cssText) {
    var s = document.getElementById('sift-curtain-css');
    if (!cssText) { if (s) s.remove(); return; }
    if (!s) {
      s = document.createElement('style');
      s.id = 'sift-curtain-css';
      (document.head || document.documentElement).appendChild(s);
    }
    s.textContent = cssText;
  };
  var initial = map[currentHost()];
  if (initial) window.__siftApplyCurtainCss(initial);
})();";
        }

        public static string GetStartPickerScript()
        {
            return @"
(function(){
  'use strict';
  if (window.__siftPickerActive) return;
  window.__siftPickerActive = true;

  var box = document.createElement('div');
  box.id = 'sift-picker-box';
  box.style.cssText = 'position:fixed;z-index:2147483646;pointer-events:none;border:2px solid #3B82F6;background:rgba(59,130,246,0.14);border-radius:4px;transition:all 60ms ease;display:none;';
  var tag = document.createElement('div');
  tag.style.cssText = 'position:fixed;z-index:2147483647;pointer-events:none;background:#171717;color:#fff;font:500 12px/1.3 system-ui,sans-serif;padding:4px 8px;border-radius:6px;box-shadow:0 4px 14px rgba(0,0,0,0.28);display:none;';
  var hint = document.createElement('div');
  hint.id = 'sift-picker-hint';
  hint.textContent = 'Click any element to hide it on this site · Ctrl+Z undo · Esc done';
  hint.style.cssText = 'position:fixed;top:12px;left:50%;transform:translateX(-50%);z-index:2147483647;background:#171717;color:#fff;font:500 12px/1.3 system-ui,sans-serif;padding:7px 14px;border-radius:999px;box-shadow:0 6px 20px rgba(0,0,0,0.3);pointer-events:none;';
  document.documentElement.appendChild(box);
  document.documentElement.appendChild(tag);
  document.documentElement.appendChild(hint);

  var current = null;
  function escIdent(s) {
    return CSS && CSS.escape ? CSS.escape(s) : s.replace(/[^a-zA-Z0-9_-]/g, '\\$&');
  }
  function buildSelector(el) {
    if (!el || el === document.body || el === document.documentElement) return null;
    if (el.id && document.querySelectorAll('#' + escIdent(el.id)).length === 1) {
      return '#' + escIdent(el.id);
    }
    var parts = [];
    var cur = el;
    while (cur && cur.nodeType === 1 && cur !== document.body && cur !== document.documentElement) {
      var seg = cur.tagName.toLowerCase();
      if (cur.id) {
        seg = '#' + escIdent(cur.id);
        parts.unshift(seg);
        break;
      }
      var cls = [];
      if (cur.classList) {
        for (var i = 0; i < cur.classList.length && cls.length < 2; i++) {
          var c = cur.classList[i];
          if (c && c.length < 36 && !/[0-9]{4,}/.test(c)) cls.push('.' + escIdent(c));
        }
      }
      if (cls.length) seg += cls.join('');
      var parent = cur.parentElement;
      if (parent) {
        var siblings = Array.prototype.filter.call(parent.children, function(x){ return x.tagName === cur.tagName; });
        if (siblings.length > 1) {
          seg += ':nth-of-type(' + (siblings.indexOf(cur) + 1) + ')';
        }
      }
      parts.unshift(seg);
      cur = parent;
    }
    return parts.join(' > ');
  }
  function describe(el) {
    var name = el.tagName.toLowerCase();
    if (el.id) name += '#' + el.id;
    else if (el.classList && el.classList.length) name += '.' + el.classList[0];
    var txt = (el.innerText || '').trim().replace(/\s+/g, ' ').slice(0, 36);
    return txt ? name + ' (' + txt + ')' : name;
  }
  function onMove(e) {
    var el = document.elementFromPoint(e.clientX, e.clientY);
    if (!el || el === box || el === tag || el === hint || el === document.body || el === document.documentElement) {
      box.style.display = 'none'; tag.style.display = 'none'; current = null; return;
    }
    current = el;
    var r = el.getBoundingClientRect();
    box.style.display = 'block';
    box.style.left = r.left + 'px'; box.style.top = r.top + 'px';
    box.style.width = r.width + 'px'; box.style.height = r.height + 'px';
    tag.style.display = 'block';
    tag.textContent = describe(el) + ' · ' + Math.round(r.width) + '×' + Math.round(r.height);
    tag.style.left = Math.max(8, Math.min(window.innerWidth - 260, r.left)) + 'px';
    tag.style.top = (r.top > 36 ? r.top - 30 : Math.min(window.innerHeight - 32, r.bottom + 6)) + 'px';
  }
  function cleanup() {
    window.__siftPickerActive = false;
    document.removeEventListener('mousemove', onMove, true);
    document.removeEventListener('click', onClick, true);
    document.removeEventListener('keydown', onKey, true);
    box.remove(); tag.remove(); hint.remove();
  }
  window.__siftStopPicker = cleanup;
  function onClick(e) {
    e.preventDefault(); e.stopPropagation(); e.stopImmediatePropagation();
    if (!current) return;
    var sel = buildSelector(current);
    if (!sel) return;
    var r = current.getBoundingClientRect();
    window.chrome.webview.postMessage({
      type: 'curtain-hide',
      selector: sel,
      label: describe(current),
      note: Math.round(r.width) + '×' + Math.round(r.height)
    });
  }
  function onKey(e) {
    if (e.key === 'Escape') {
      e.preventDefault(); e.stopPropagation();
      cleanup();
      window.chrome.webview.postMessage({ type: 'curtain-done' });
    } else if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'z') {
      e.preventDefault(); e.stopPropagation();
      window.chrome.webview.postMessage({ type: 'curtain-undo' });
    }
  }
  document.addEventListener('mousemove', onMove, true);
  document.addEventListener('click', onClick, true);
  document.addEventListener('keydown', onKey, true);
})();";
        }
    }
}
