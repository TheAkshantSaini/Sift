using System;
using System.Collections.Generic;
using System.Text;
using Sift.Models;

namespace Sift.Core
{
    /// <summary>
    /// Built-in Extensions Hub: 9 consolidated, lightweight power extensions implemented
    /// as self-contained JavaScript injected into active WebView2 tabs. Zero external
    /// downloads, 0 KB idle RAM overhead, and persisted per-setting in AppSettings.
    /// </summary>
    public static class ExtensionsHub
    {
        public sealed class ExtensionDef
        {
            public string Id { get; }
            public string Name { get; }
            public string Description { get; }
            public string Category { get; }
            public string Icon { get; }
            public bool DefaultOn { get; }
            public bool HasLauncher { get; }
            public bool RunOnNavigate { get; }
            public string EnableScript { get; }
            public string DisableScript { get; }
            public string NavigateScript { get; }

            public ExtensionDef(
                string id,
                string name,
                string description,
                string category,
                string icon,
                bool defaultOn,
                string enableScript,
                string disableScript,
                bool runOnNavigate = true,
                bool hasLauncher = false,
                string navigateScript = null)
            {
                Id = id;
                Name = name;
                Description = description;
                Category = category;
                Icon = icon;
                DefaultOn = defaultOn;
                EnableScript = enableScript;
                DisableScript = disableScript;
                RunOnNavigate = runOnNavigate;
                HasLauncher = hasLauncher;
                NavigateScript = navigateScript ?? enableScript;
            }
        }

        public static readonly IReadOnlyList<ExtensionDef> All = BuildAll();

        // ─────────────────────────────────────────────────────────────────
        //  1. Immersive Translate (Web, Bilingual, Selection, Input-box)
        // ─────────────────────────────────────────────────────────────────
        private const string ImmersiveTranslateEnable = @"
(function(){
  'use strict';
  if (document.getElementById('sift-trans-bar')) return;
  window.__siftImmTrans = true;

  var targetLang = localStorage.getItem('__sift_trans_lang') || 'en';
  var bilingualActive = false;

  var bar = document.createElement('div');
  bar.id = 'sift-trans-bar';
  bar.style.cssText = [
    'position:fixed;bottom:16px;left:50%;transform:translateX(-50%);',
    'background:rgba(26,115,232,.95);backdrop-filter:blur(10px);',
    'color:#fff;border-radius:50px;padding:6px 14px;',
    'display:flex;align-items:center;gap:8px;',
    'z-index:2147483647;font:600 12px system-ui;',
    'box-shadow:0 4px 20px rgba(0,0,0,.35);white-space:nowrap;'
  ].join('');

  var langSel = document.createElement('select');
  langSel.style.cssText = 'background:#1558b0;border:none;color:#fff;border-radius:12px;padding:3px 6px;font:600 12px system-ui;cursor:pointer;outline:none;';
  [['en','English'],['fr','Français'],['de','Deutsch'],['es','Español'],
   ['ja','日本語'],['ko','한국어'],['zh-CN','中文'],['ar','العربية'],
   ['pt','Português'],['ru','Русский'],['hi','हिन्दी']
  ].forEach(function(p){
    var o = document.createElement('option');
    o.value = p[0]; o.textContent = p[1];
    if (p[0] === targetLang) o.selected = true;
    langSel.appendChild(o);
  });
  langSel.onchange = function(){
    targetLang = langSel.value;
    localStorage.setItem('__sift_trans_lang', targetLang);
  };

  function mkBtn(label, fn) {
    var b = document.createElement('button');
    b.textContent = label;
    b.style.cssText = 'background:rgba(255,255,255,.18);border:none;color:#fff;border-radius:20px;padding:4px 11px;cursor:pointer;font:600 12px system-ui;';
    b.onclick = fn;
    return b;
  }

  function translatePage() {
    if (!/^https?:/i.test(location.protocol)) return;
    location.href = 'https://translate.google.com/translate?sl=auto&tl=' + encodeURIComponent(targetLang) + '&u=' + encodeURIComponent(location.href);
  }

  function toggleBilingual() {
    if (bilingualActive) {
      document.querySelectorAll('.sift-trans-pair').forEach(function(el){ el.remove(); });
      bilingualActive = false;
      return;
    }
    bilingualActive = true;
    var paras = Array.prototype.slice.call(document.querySelectorAll('p,h1,h2,h3,li,blockquote'))
      .filter(function(el){
        if (el.closest('#sift-trans-bar,.sift-trans-pair')) return false;
        var t = (el.innerText || '').trim();
        return t.length > 20 && el.offsetParent !== null;
      }).slice(0, 60);

    paras.forEach(function(p){
      var orig = (p.innerText || '').trim().slice(0, 500);
      if (!orig) return;
      var wrap = document.createElement('div');
      wrap.className = 'sift-trans-pair';
      wrap.style.cssText = 'border-left:3px solid #1a73e8;margin:4px 0 8px 0;padding-left:8px;opacity:.92;';
      var trans = document.createElement('div');
      trans.style.cssText = 'color:#1a73e8;font-style:italic;font-size:.92em;';
      trans.textContent = 'Translating...';
      wrap.appendChild(trans);
      if (p.parentNode) p.parentNode.insertBefore(wrap, p.nextSibling);

      var gtUrl = 'https://translate.googleapis.com/translate_a/single?client=gtx&sl=auto&tl=' +
        encodeURIComponent(targetLang) + '&dt=t&q=' + encodeURIComponent(orig);
      fetch(gtUrl)
        .then(function(r){ return r.json(); })
        .then(function(d){
          var txt = (d[0] || []).map(function(s){ return s[0] || ''; }).join('');
          trans.textContent = txt || orig;
        })
        .catch(function(){ trans.textContent = '[Translation unavailable]'; });
    });
  }

  if (!window.__siftImmTransHooks) {
    window.__siftImmTransHooks = true;
    document.addEventListener('mouseup', function(){
      if (!window.__siftImmTrans) return;
      var sel = window.getSelection ? window.getSelection().toString().trim() : '';
      var old = document.getElementById('sift-trans-bubble');
      if (old) old.remove();
      if (!sel || sel.length < 2) return;
      var div = document.createElement('div');
      div.id = 'sift-trans-bubble';
      div.style.cssText = 'position:fixed;bottom:68px;right:16px;background:#1a73e8;color:#fff;padding:7px 14px;border-radius:8px;cursor:pointer;font:600 12px system-ui;z-index:2147483647;box-shadow:0 2px 10px rgba(0,0,0,.35);';
      div.textContent = '🌐 Translate selection';
      div.onclick = function(){
        var lang = localStorage.getItem('__sift_trans_lang') || 'en';
        window.open('https://translate.google.com/?sl=auto&tl=' + encodeURIComponent(lang) + '&text=' + encodeURIComponent(sel) + '&op=translate', '_blank');
        div.remove();
      };
      (document.body || document.documentElement).appendChild(div);
      setTimeout(function(){ var b = document.getElementById('sift-trans-bubble'); if (b) b.remove(); }, 6000);
    });

    document.addEventListener('keydown', function(e){
      if (!window.__siftImmTrans) return;
      if (!(e.ctrlKey && e.shiftKey && (e.key === 'T' || e.key === 't'))) return;
      var el = document.activeElement;
      if (!el || (el.tagName !== 'INPUT' && el.tagName !== 'TEXTAREA')) return;
      var text = (el.value || '').trim();
      if (!text) return;
      var lang = localStorage.getItem('__sift_trans_lang') || 'en';
      fetch('https://translate.googleapis.com/translate_a/single?client=gtx&sl=auto&tl=' + encodeURIComponent(lang) + '&dt=t&q=' + encodeURIComponent(text))
        .then(function(r){ return r.json(); })
        .then(function(d){
          var t = (d[0] || []).map(function(s){ return s[0] || ''; }).join('');
          if (t) el.value = t;
        }).catch(function(){});
    });
  }

  bar.appendChild(document.createTextNode('🌐'));
  bar.appendChild(langSel);
  bar.appendChild(mkBtn('Bilingual', toggleBilingual));
  bar.appendChild(mkBtn('Full Page', translatePage));
  bar.appendChild(mkBtn('✕', function(){ bar.remove(); }));
  document.documentElement.appendChild(bar);
})();";

        private const string ImmersiveTranslateDisable = @"
(function(){
  ['sift-trans-bar','sift-trans-bubble'].forEach(function(id){
    var el = document.getElementById(id); if (el) el.remove();
  });
  document.querySelectorAll('.sift-trans-pair').forEach(function(el){ el.remove(); });
  window.__siftImmTrans = false;
})();";

        // ─────────────────────────────────────────────────────────────────
        //  2. Image Lens & OCR (Google Lens Lookup + Drag-to-OCR Region)
        // ─────────────────────────────────────────────────────────────────
        private const string ImageLensEnable = @"
(function(){
  'use strict';
  window.__siftLens = true;
  if (document.getElementById('sift-lens-bar')) return;

  var bar = document.createElement('div');
  bar.id = 'sift-lens-bar';
  bar.style.cssText = 'position:fixed;top:12px;right:12px;background:rgba(28,28,32,.92);backdrop-filter:blur(10px);color:#fff;border-radius:10px;padding:5px 8px;display:flex;gap:6px;align-items:center;z-index:2147483647;font:600 11.5px system-ui;box-shadow:0 4px 14px rgba(0,0,0,.4);border:1px solid rgba(255,255,255,.15);';

  function mkBtn(text, fn) {
    var b = document.createElement('button');
    b.textContent = text;
    b.style.cssText = 'background:rgba(255,255,255,.14);color:#fff;border:none;border-radius:6px;padding:4px 9px;cursor:pointer;font:600 11.5px system-ui;';
    b.onclick = fn;
    return b;
  }

  function extractTextInRect(rx1, ry1, rx2, ry2) {
    var out = [];
    var walker = document.createTreeWalker(document.body || document.documentElement, NodeFilter.SHOW_TEXT, null);
    var node;
    while ((node = walker.nextNode())) {
      if (!node.nodeValue || !node.nodeValue.trim()) continue;
      var p = node.parentElement;
      if (!p || p.closest('#sift-lens-bar,#sift-ocr-result')) continue;
      try {
        var range = document.createRange();
        range.selectNodeContents(node);
        var rect = range.getBoundingClientRect();
        if (rect.width === 0 || rect.height === 0) continue;
        if (rect.right >= rx1 && rect.left <= rx2 && rect.bottom >= ry1 && rect.top <= ry2) {
          out.push(node.nodeValue.trim());
        }
      } catch(_) {}
    }
    return out.join(' ').replace(/\s+/g, ' ').trim();
  }

  function showOcrOverlay(rx, ry, extractedText, imgSrc) {
    var old = document.getElementById('sift-ocr-result');
    if (old) old.remove();
    var card = document.createElement('div');
    card.id = 'sift-ocr-result';
    card.style.cssText = 'position:fixed;left:' + Math.min(window.innerWidth - 340, Math.max(12, rx)) + 'px;top:' + Math.min(window.innerHeight - 220, Math.max(12, ry)) + 'px;width:320px;background:rgba(26,26,30,.96);color:#fff;border-radius:12px;padding:12px;z-index:2147483647;font:12.5px system-ui;box-shadow:0 8px 28px rgba(0,0,0,.55);border:1px solid rgba(255,255,255,.16);';
    var hdr = document.createElement('div');
    hdr.style.cssText = 'display:flex;justify-content:space-between;align-items:center;margin-bottom:8px;font-weight:600;';
    hdr.textContent = '🔍 Extracted Text / Visual Lens';
    var x = mkBtn('✕', function(){ card.remove(); });
    hdr.appendChild(x);
    card.appendChild(hdr);

    var ta = document.createElement('textarea');
    ta.value = extractedText || '(No selectable DOM text in region — use Google Lens below for image/video OCR)';
    ta.style.cssText = 'width:100%;height:90px;background:rgba(255,255,255,.08);color:#fff;border:1px solid rgba(255,255,255,.15);border-radius:8px;padding:7px;font:12px system-ui;resize:vertical;box-sizing:border-box;';
    card.appendChild(ta);

    var row = document.createElement('div');
    row.style.cssText = 'display:flex;gap:8px;margin-top:8px;';
    row.appendChild(mkBtn('Copy Text', function(){
      if (navigator.clipboard) navigator.clipboard.writeText(ta.value);
      card.remove();
    }));
    row.appendChild(mkBtn('Google Lens →', function(){
      var targetUrl = imgSrc && /^https?:/i.test(imgSrc) ? imgSrc : location.href;
      window.open('https://lens.google.com/uploadbyurl?url=' + encodeURIComponent(targetUrl), '_blank');
      card.remove();
    }));
    card.appendChild(row);
    document.documentElement.appendChild(card);
  }

  function startRegionDrag() {
    var overlay = document.createElement('div');
    overlay.style.cssText = 'position:fixed;top:0;left:0;width:100vw;height:100vh;z-index:2147483645;cursor:crosshair;background:rgba(0,0,0,.14);';
    var sel = document.createElement('div');
    sel.style.cssText = 'position:fixed;border:2px dashed #4da3ff;background:rgba(77,163,255,.12);pointer-events:none;z-index:2147483646;display:none;';
    document.documentElement.appendChild(overlay);
    document.documentElement.appendChild(sel);
    var sx = 0, sy = 0, dragging = false;
    overlay.onmousedown = function(e){ sx = e.clientX; sy = e.clientY; dragging = true; e.preventDefault(); };
    overlay.onmousemove = function(e){
      if (!dragging) return;
      var x = Math.min(sx, e.clientX), y = Math.min(sy, e.clientY);
      sel.style.left = x + 'px'; sel.style.top = y + 'px';
      sel.style.width = Math.abs(e.clientX - sx) + 'px';
      sel.style.height = Math.abs(e.clientY - sy) + 'px';
      sel.style.display = 'block';
    };
    overlay.onmouseup = function(e){
      dragging = false;
      var x1 = Math.min(sx, e.clientX), y1 = Math.min(sy, e.clientY);
      var x2 = Math.max(sx, e.clientX), y2 = Math.max(sy, e.clientY);
      overlay.remove(); sel.remove();
      if (x2 - x1 < 10 || y2 - y1 < 10) return;
      var cx = (x1 + x2) / 2, cy = (y1 + y2) / 2;
      var el = document.elementFromPoint(cx, cy);
      var img = el && el.tagName === 'IMG' ? (el.currentSrc || el.src) : '';
      var txt = extractTextInRect(x1, y1, x2, y2);
      showOcrOverlay(x1, y2 + 8, txt, img);
    };
    document.addEventListener('keydown', function esc(e){
      if (e.key === 'Escape') { overlay.remove(); sel.remove(); document.removeEventListener('keydown', esc); }
    });
  }

  function pickImageMode() {
    document.body.style.cursor = 'crosshair';
    function onClick(e) {
      e.preventDefault(); e.stopPropagation();
      document.body.style.cursor = '';
      document.removeEventListener('click', onClick, true);
      var img = e.target && e.target.closest ? e.target.closest('img') : null;
      var src = img ? (img.currentSrc || img.src) : '';
      if (src && /^https?:/i.test(src)) {
        window.open('https://lens.google.com/uploadbyurl?url=' + encodeURIComponent(src), '_blank');
      }
    }
    document.addEventListener('click', onClick, true);
  }

  if (!window.__siftLensHook) {
    window.__siftLensHook = true;
    document.addEventListener('contextmenu', function(e){
      if (!window.__siftLens || !e.altKey) return;
      var img = e.target && e.target.closest ? e.target.closest('img') : null;
      if (!img) return;
      var src = img.currentSrc || img.src;
      if (src && /^https?:/i.test(src)) {
        e.preventDefault();
        window.open('https://lens.google.com/uploadbyurl?url=' + encodeURIComponent(src), '_blank');
      }
    }, true);
  }

  bar.appendChild(mkBtn('🔍 OCR Region', startRegionDrag));
  bar.appendChild(mkBtn('🖼 Pick Image', pickImageMode));
  bar.appendChild(mkBtn('✕', function(){ bar.remove(); }));
  document.documentElement.appendChild(bar);
})();";

        private const string ImageLensDisable = @"
(function(){
  ['sift-lens-bar','sift-ocr-result'].forEach(function(id){
    var el = document.getElementById(id); if (el) el.remove();
  });
  window.__siftLens = false;
})();";

        // ─────────────────────────────────────────────────────────────────
        //  3. PDF & EPUB Reader Suite
        // ─────────────────────────────────────────────────────────────────
        private const string PdfEpubEnable = @"
(function(){
  'use strict';
  window.__siftDocReader = true;

  if (!window.__siftEpubHook) {
    window.__siftEpubHook = true;
    document.addEventListener('click', function(e){
      if (!window.__siftDocReader) return;
      var a = e.target && e.target.closest ? e.target.closest('a[href]') : null;
      if (!a || !a.href || !/\.epub(\?|#|$)/i.test(a.href)) return;
      e.preventDefault();
      window.open('https://futurepress.github.io/epub.js/examples/viewer.html?' + encodeURIComponent(a.href), '_blank');
    }, true);
  }

  var isPdf = /\.pdf(\?|#|$)/i.test(location.href) || document.contentType === 'application/pdf';
  if (!isPdf || document.getElementById('sift-pdf-toolbar')) return;

  var toolbar = document.createElement('div');
  toolbar.id = 'sift-pdf-toolbar';
  toolbar.style.cssText = 'position:fixed;top:10px;left:50%;transform:translateX(-50%);background:rgba(30,30,34,.92);color:#fff;border-radius:50px;padding:6px 14px;display:flex;gap:8px;align-items:center;z-index:2147483647;font:600 12px system-ui;box-shadow:0 4px 16px rgba(0,0,0,.5);';

  function mkTool(label, fn) {
    var b = document.createElement('button');
    b.textContent = label;
    b.style.cssText = 'background:rgba(255,255,255,.14);border:none;color:#fff;border-radius:20px;padding:4px 11px;cursor:pointer;font:600 12px system-ui;';
    b.onclick = fn;
    return b;
  }

  toolbar.appendChild(document.createTextNode('📖 PDF Tools'));
  toolbar.appendChild(mkTool('🔍 Find', function(){
    var q = prompt('Search in document:', '');
    if (q) window.find(q);
  }));
  toolbar.appendChild(mkTool('⤓ Print / Save', function(){ window.print(); }));
  toolbar.appendChild(mkTool('✕', function(){ toolbar.remove(); }));
  document.documentElement.appendChild(toolbar);
})();";

        private const string PdfEpubDisable = @"
(function(){
  var t = document.getElementById('sift-pdf-toolbar');
  if (t) t.remove();
  window.__siftDocReader = false;
})();";

        // ─────────────────────────────────────────────────────────────────
        //  4. Keepa – Amazon Price History & Deal Tracker
        // ─────────────────────────────────────────────────────────────────
        private const string KeepaEnable = @"
(function(){
  'use strict';
  if (!/amazon\./i.test(location.hostname)) return;
  if (document.getElementById('sift-keepa')) return;
  window.__siftKeepa = true;
  var asin = (document.querySelector('#ASIN') || {}).value
    || ((location.pathname.match(/\/dp\/([A-Z0-9]{10})/) || [])[1])
    || ((location.pathname.match(/\/gp\/product\/([A-Z0-9]{10})/) || [])[1]);
  if (!asin) return;

  var bar = document.createElement('div');
  bar.id = 'sift-keepa';
  bar.style.cssText = 'background:linear-gradient(135deg,#232f3e,#37475a);padding:10px 18px;display:flex;align-items:center;gap:14px;border-bottom:2px solid #febd69;font-family:system-ui;color:#fff;';

  var link = document.createElement('a');
  link.href = 'https://keepa.com/#!product/1-' + asin;
  link.target = '_blank';
  link.style.cssText = 'color:#febd69;font:600 13.5px system-ui;text-decoration:none;';
  link.textContent = '📈 Keepa Price History (ASIN: ' + asin + ') →';

  var alertBtn = document.createElement('button');
  alertBtn.style.cssText = 'background:#febd69;border:none;color:#111;border-radius:6px;padding:5px 12px;cursor:pointer;font:600 12px system-ui;';
  alertBtn.textContent = '🔔 Track & Price Alert';
  alertBtn.onclick = function(){ window.open('https://keepa.com/#!product/1-' + asin, '_blank'); };

  var closeBtn = document.createElement('button');
  closeBtn.style.cssText = 'margin-left:auto;background:transparent;border:none;color:#ccc;cursor:pointer;font-size:14px;';
  closeBtn.textContent = '✕';
  closeBtn.onclick = function(){ bar.remove(); };

  bar.appendChild(link);
  bar.appendChild(alertBtn);
  bar.appendChild(closeBtn);
  var main = document.getElementById('dp') || document.querySelector('#centerCol') || document.body;
  if (main) main.prepend(bar);
})();";

        private const string KeepaDisable = @"
(function(){
  var el = document.getElementById('sift-keepa');
  if (el) el.remove();
  window.__siftKeepa = false;
})();";

        // ─────────────────────────────────────────────────────────────────
        //  5. Focus & Notes Hub (Pomodoro + Time Tracker + Source Notes)
        // ─────────────────────────────────────────────────────────────────
        private const string FocusHubEnable = @"
(function(){
  'use strict';
  if (document.getElementById('sift-focus-hub')) return;

  var WORK_S = 25 * 60, BREAK_S = 5 * 60;
  var pomState = 'idle', pomRemaining = WORK_S, isWork = true, pomTimer = null;
  var hostKey = '__sift_track_' + (location.hostname || 'local');
  var trackStart = Date.now();
  var trackTotal = parseInt(localStorage.getItem(hostKey) || '0', 10) || 0;
  var trackTimer = null;
  var notesKey = '__sift_notes_' + (location.hostname || 'local');
  var notesSaved = localStorage.getItem(notesKey) || '';

  var hub = document.createElement('div');
  hub.id = 'sift-focus-hub';
  hub.style.cssText = 'position:fixed;bottom:20px;right:20px;width:270px;background:rgba(28,28,32,.95);backdrop-filter:blur(14px);color:#fff;border-radius:16px;box-shadow:0 8px 32px rgba(0,0,0,.55);z-index:2147483647;font:13px system-ui;overflow:hidden;border:1px solid rgba(255,255,255,.14);';

  var hdr = document.createElement('div');
  hdr.style.cssText = 'background:rgba(255,255,255,.07);padding:8px 12px;display:flex;justify-content:space-between;align-items:center;cursor:move;user-select:none;';
  var titleEl = document.createElement('b');
  titleEl.style.fontSize = '13px';
  titleEl.textContent = '🎯 Focus & Notes';
  var closeX = document.createElement('span');
  closeX.textContent = '✕';
  closeX.style.cssText = 'cursor:pointer;opacity:.7;font-size:15px;padding:0 4px;';
  hdr.appendChild(titleEl);
  hdr.appendChild(closeX);

  var tabBar = document.createElement('div');
  tabBar.style.cssText = 'display:flex;border-bottom:1px solid rgba(255,255,255,.1);';
  var panels = {};
  var tabButtons = [];

  ['🍅 Pomodoro', '⏱ Tracker', '📝 Notes'].forEach(function(label, i){
    var tab = document.createElement('div');
    tab.textContent = label;
    tab.style.cssText = 'flex:1;text-align:center;padding:7px 4px;cursor:pointer;font:600 11px system-ui;opacity:' + (i === 0 ? '1' : '.55') + ';' + (i === 0 ? 'border-bottom:2px solid #0a84ff;' : '');
    tab.onclick = function(){
      tabButtons.forEach(function(t){ t.style.opacity = '.55'; t.style.borderBottom = 'none'; });
      tab.style.opacity = '1'; tab.style.borderBottom = '2px solid #0a84ff';
      Object.keys(panels).forEach(function(k){ panels[k].style.display = k == String(i) ? 'block' : 'none'; });
    };
    tabButtons.push(tab);
    tabBar.appendChild(tab);
  });

  // Tab 0: Pomodoro
  var pomPanel = document.createElement('div');
  pomPanel.style.cssText = 'padding:14px;text-align:center;';
  panels[0] = pomPanel;
  var pomLabel = document.createElement('div');
  pomLabel.style.cssText = 'font:11px system-ui;opacity:.65;margin-bottom:4px;';
  var pomDisplay = document.createElement('div');
  pomDisplay.style.cssText = 'font:700 34px/1.1 system-ui;letter-spacing:2px;margin-bottom:10px;';
  var pomBtns = document.createElement('div');
  pomBtns.style.cssText = 'display:flex;gap:6px;justify-content:center;';

  function fmt(s){ var m = Math.floor(s / 60); return (m < 10 ? '0' : '') + m + ':' + (s % 60 < 10 ? '0' : '') + (s % 60); }
  function pomRender(){
    pomLabel.textContent = isWork ? '🍅 Focus session' : '☕ Short break';
    pomDisplay.textContent = fmt(pomRemaining);
  }
  function mkBtn(t, fn, bg){
    var b = document.createElement('button');
    b.textContent = t; b.onclick = fn;
    b.style.cssText = 'flex:1;background:' + (bg || 'rgba(255,255,255,.14)') + ';border:none;color:#fff;border-radius:8px;padding:6px 0;cursor:pointer;font:600 11.5px system-ui;';
    return b;
  }
  function buildPomBtns(){
    pomBtns.innerHTML = '';
    pomBtns.appendChild(mkBtn(pomState === 'running' ? 'Pause' : 'Start', function(){
      if (pomState === 'running') { clearInterval(pomTimer); pomState = 'paused'; }
      else {
        pomState = 'running';
        pomTimer = setInterval(function(){
          pomRemaining--;
          if (pomRemaining <= 0) {
            clearInterval(pomTimer); pomState = 'idle';
            isWork = !isWork; pomRemaining = isWork ? WORK_S : BREAK_S;
            buildPomBtns();
          }
          pomRender();
        }, 1000);
      }
      pomRender(); buildPomBtns();
    }, '#0a84ff'));
    pomBtns.appendChild(mkBtn('↺', function(){ clearInterval(pomTimer); pomState = 'idle'; isWork = true; pomRemaining = WORK_S; pomRender(); buildPomBtns(); }));
    pomBtns.appendChild(mkBtn('Skip', function(){ clearInterval(pomTimer); pomState = 'idle'; isWork = !isWork; pomRemaining = isWork ? WORK_S : BREAK_S; pomRender(); buildPomBtns(); }));
  }
  pomRender(); buildPomBtns();
  pomPanel.appendChild(pomLabel); pomPanel.appendChild(pomDisplay); pomPanel.appendChild(pomBtns);

  // Tab 1: Time Tracker
  var timerPanel = document.createElement('div');
  timerPanel.style.cssText = 'padding:14px;text-align:center;display:none;';
  panels[1] = timerPanel;
  var timerDisplay = document.createElement('div');
  timerDisplay.style.cssText = 'font:700 30px/1.1 system-ui;letter-spacing:1px;margin-bottom:6px;';
  var timerSub = document.createElement('div');
  timerSub.style.cssText = 'font:11px system-ui;opacity:.6;margin-bottom:10px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;';
  var timerBtns = document.createElement('div');
  timerBtns.style.cssText = 'display:flex;gap:8px;';
  var timerRunning = true;

  function fmtMs(ms){
    var s = Math.floor(ms / 1000), m = Math.floor(s / 60), h = Math.floor(m / 60);
    return (h ? h + 'h ' : '') + ((m % 60) ? ((m % 60) + 'm ') : '') + (s % 60) + 's';
  }
  function timerRender(){
    var elapsed = timerRunning ? (Date.now() - trackStart + trackTotal) : trackTotal;
    timerDisplay.textContent = fmtMs(elapsed);
    timerSub.textContent = 'Time on ' + (location.hostname || 'this page');
  }
  trackTimer = setInterval(function(){ if (timerRunning) timerRender(); }, 1000);
  timerRender();
  timerBtns.appendChild(mkBtn('Pause / Resume', function(){
    if (timerRunning) { trackTotal += Date.now() - trackStart; timerRunning = false; }
    else { trackStart = Date.now(); timerRunning = true; }
    localStorage.setItem(hostKey, String(trackTotal));
    timerRender();
  }, '#0a84ff'));
  timerBtns.appendChild(mkBtn('Reset', function(){
    trackTotal = 0; trackStart = Date.now();
    localStorage.removeItem(hostKey);
    timerRender();
  }));
  timerPanel.appendChild(timerDisplay); timerPanel.appendChild(timerSub); timerPanel.appendChild(timerBtns);

  // Tab 2: Source-Linked Notes
  var notesPanel = document.createElement('div');
  notesPanel.style.cssText = 'padding:10px;display:none;';
  panels[2] = notesPanel;
  var ta = document.createElement('textarea');
  ta.value = notesSaved;
  ta.placeholder = 'Notes saved per site...';
  ta.style.cssText = 'width:100%;height:115px;background:rgba(255,255,255,.08);border:none;border-radius:8px;padding:8px;color:#fff;font:12.5px system-ui;resize:none;outline:none;box-sizing:border-box;';
  ta.oninput = function(){ localStorage.setItem(notesKey, ta.value); };
  var clipBtn = mkBtn('📎 Clip Selection / URL', function(){
    var sel = (window.getSelection ? window.getSelection().toString().trim() : '');
    var entry = (sel ? '""' + sel + '""\n' : '') + location.href + '\n---\n';
    ta.value = (ta.value ? ta.value + '\n' : '') + entry;
    localStorage.setItem(notesKey, ta.value);
  });
  clipBtn.style.marginTop = '6px';
  clipBtn.style.width = '100%';
  notesPanel.appendChild(ta);
  notesPanel.appendChild(clipBtn);

  hub.appendChild(hdr); hub.appendChild(tabBar);
  hub.appendChild(pomPanel); hub.appendChild(timerPanel); hub.appendChild(notesPanel);
  document.documentElement.appendChild(hub);

  function saveTime(){
    if (timerRunning) localStorage.setItem(hostKey, String(Date.now() - trackStart + trackTotal));
  }
  window.addEventListener('beforeunload', saveTime);

  var ox = 0, oy = 0, dragging = false;
  function onMove(e){ if (!dragging) return; hub.style.right = 'auto'; hub.style.bottom = 'auto'; hub.style.left = (e.clientX - ox) + 'px'; hub.style.top = (e.clientY - oy) + 'px'; }
  function onUp(){ dragging = false; }
  hdr.onmousedown = function(e){ dragging = true; ox = e.clientX - hub.offsetLeft; oy = e.clientY - hub.offsetTop; e.preventDefault(); };
  document.addEventListener('mousemove', onMove);
  document.addEventListener('mouseup', onUp);

  closeX.onclick = function(){
    clearInterval(pomTimer); clearInterval(trackTimer);
    document.removeEventListener('mousemove', onMove);
    document.removeEventListener('mouseup', onUp);
    saveTime();
    hub.remove();
  };
})();";

        private const string FocusHubDisable = @"
(function(){
  var el = document.getElementById('sift-focus-hub');
  if (el) {
    var x = el.querySelector('span');
    if (x) x.click(); else el.remove();
  }
})();";

        // ─────────────────────────────────────────────────────────────────
        //  6. Page Display Controls (Brightness / Contrast / Saturation / Dark)
        // ─────────────────────────────────────────────────────────────────
        private const string DisplayFilterApplyScript = @"
(function(){
  'use strict';
  var b = parseInt(localStorage.getItem('__sift_disp_brightness') || '100', 10);
  var c = parseInt(localStorage.getItem('__sift_disp_contrast') || '100', 10);
  var s = parseInt(localStorage.getItem('__sift_disp_saturation') || '100', 10);
  var dark = localStorage.getItem('__sift_disp_dark') === '1';
  var f = 'brightness(' + b + '%) contrast(' + c + '%) saturate(' + s + '%)';
  var darkEl = document.getElementById('sift-dark-reader');
  if (dark) {
    document.documentElement.style.filter = '';
    if (!darkEl) {
      darkEl = document.createElement('style');
      darkEl.id = 'sift-dark-reader';
      (document.head || document.documentElement).appendChild(darkEl);
    }
    darkEl.textContent = 'html{background:#111!important;filter:invert(0.90) hue-rotate(180deg) ' + f + '!important;}img,video,picture,canvas,svg,iframe{filter:invert(1) hue-rotate(180deg)!important;}';
  } else {
    if (darkEl) darkEl.remove();
    document.documentElement.style.filter = (b === 100 && c === 100 && s === 100) ? '' : f;
  }
})();";

        private const string DisplayControlsEnable = @"
(function(){
  'use strict';
  var apply = function(){
    var b = parseInt(localStorage.getItem('__sift_disp_brightness') || '100', 10);
    var c = parseInt(localStorage.getItem('__sift_disp_contrast') || '100', 10);
    var s = parseInt(localStorage.getItem('__sift_disp_saturation') || '100', 10);
    var dark = localStorage.getItem('__sift_disp_dark') === '1';
    var f = 'brightness(' + b + '%) contrast(' + c + '%) saturate(' + s + '%)';
    var darkEl = document.getElementById('sift-dark-reader');
    if (dark) {
      document.documentElement.style.filter = '';
      if (!darkEl) { darkEl = document.createElement('style'); darkEl.id = 'sift-dark-reader'; (document.head || document.documentElement).appendChild(darkEl); }
      darkEl.textContent = 'html{background:#111!important;filter:invert(0.90) hue-rotate(180deg) ' + f + '!important;}img,video,picture,canvas,svg,iframe{filter:invert(1) hue-rotate(180deg)!important;}';
    } else {
      if (darkEl) darkEl.remove();
      document.documentElement.style.filter = (b === 100 && c === 100 && s === 100) ? '' : f;
    }
  };
  apply();
  if (document.getElementById('sift-display-panel')) return;

  var vals = {
    brightness: parseInt(localStorage.getItem('__sift_disp_brightness') || '100', 10),
    contrast: parseInt(localStorage.getItem('__sift_disp_contrast') || '100', 10),
    saturation: parseInt(localStorage.getItem('__sift_disp_saturation') || '100', 10),
    dark: localStorage.getItem('__sift_disp_dark') === '1'
  };

  var panel = document.createElement('div');
  panel.id = 'sift-display-panel';
  panel.style.cssText = 'position:fixed;top:12px;right:12px;width:236px;background:rgba(28,28,32,.96);backdrop-filter:blur(14px);color:#fff;border-radius:14px;padding:0 0 12px;z-index:2147483647;box-shadow:0 8px 28px rgba(0,0,0,.6);font:13px system-ui;border:1px solid rgba(255,255,255,.15);';

  var ph = document.createElement('div');
  ph.style.cssText = 'padding:10px 14px 8px;display:flex;justify-content:space-between;align-items:center;border-bottom:1px solid rgba(255,255,255,.1);';
  ph.innerHTML = '<b>🎨 Display Controls</b>';
  var closeX = document.createElement('span');
  closeX.textContent = '✕';
  closeX.style.cssText = 'cursor:pointer;opacity:.65;font-size:15px;';
  closeX.onclick = function(){ panel.remove(); };
  ph.appendChild(closeX);
  panel.appendChild(ph);

  var sliders = [];
  function mkSlider(label, key, min, max){
    var row = document.createElement('div');
    row.style.cssText = 'padding:8px 14px 0;';
    var lbl = document.createElement('div');
    lbl.style.cssText = 'display:flex;justify-content:space-between;font:11px system-ui;opacity:.7;margin-bottom:3px;';
    var valSpan = document.createElement('span');
    valSpan.textContent = vals[key] + '%';
    lbl.appendChild(document.createTextNode(label));
    lbl.appendChild(valSpan);
    var inp = document.createElement('input');
    inp.type = 'range'; inp.min = min; inp.max = max; inp.value = vals[key];
    inp.style.cssText = 'width:100%;accent-color:#0a84ff;';
    inp.oninput = function(){
      vals[key] = parseInt(inp.value, 10);
      valSpan.textContent = vals[key] + '%';
      localStorage.setItem('__sift_disp_' + key, String(vals[key]));
      apply();
    };
    sliders.push({ key: key, inp: inp, span: valSpan });
    row.appendChild(lbl); row.appendChild(inp);
    panel.appendChild(row);
  }
  mkSlider('Brightness', 'brightness', 20, 180);
  mkSlider('Contrast', 'contrast', 50, 200);
  mkSlider('Saturation', 'saturation', 0, 200);

  var darkRow = document.createElement('label');
  darkRow.style.cssText = 'padding:10px 14px 0;display:flex;align-items:center;gap:8px;cursor:pointer;font-size:12.5px;';
  var darkCheck = document.createElement('input');
  darkCheck.type = 'checkbox'; darkCheck.checked = vals.dark; darkCheck.style.accentColor = '#0a84ff';
  darkCheck.onchange = function(){
    vals.dark = darkCheck.checked;
    localStorage.setItem('__sift_disp_dark', vals.dark ? '1' : '0');
    apply();
  };
  darkRow.appendChild(darkCheck);
  darkRow.appendChild(document.createTextNode('🌙 Dark Reader'));
  panel.appendChild(darkRow);

  var resetBtn = document.createElement('button');
  resetBtn.textContent = '↺ Reset to defaults';
  resetBtn.style.cssText = 'margin:10px 14px 0;width:calc(100% - 28px);background:rgba(255,255,255,.12);border:none;color:#fff;border-radius:8px;padding:6px 0;cursor:pointer;font:600 11.5px system-ui;';
  resetBtn.onclick = function(){
    sliders.forEach(function(s){
      vals[s.key] = 100; s.inp.value = 100; s.span.textContent = '100%';
      localStorage.setItem('__sift_disp_' + s.key, '100');
    });
    vals.dark = false; darkCheck.checked = false;
    localStorage.setItem('__sift_disp_dark', '0');
    apply();
  };
  panel.appendChild(resetBtn);
  document.documentElement.appendChild(panel);
})();";

        private const string DisplayControlsDisable = @"
(function(){
  var p = document.getElementById('sift-display-panel'); if (p) p.remove();
  var d = document.getElementById('sift-dark-reader'); if (d) d.remove();
  document.documentElement.style.filter = '';
})();";

        // ─────────────────────────────────────────────────────────────────
        //  7. Video Suite (Speed / Rotate / Flip / Zoom / Loop / Download / YT Skip)
        // ─────────────────────────────────────────────────────────────────
        private const string VideoSuiteEnable = @"
(function(){
  'use strict';
  if (window.__siftVideoSuite) return;
  window.__siftVideoSuite = true;

  if (/youtube\.com/i.test(location.hostname)) {
    var ytStyle = document.createElement('style');
    ytStyle.id = 'sift-yt-ads';
    ytStyle.textContent = '.ad-showing .ytp-ad-module{display:none!important;}.ytd-banner-promo-renderer,.ytd-statement-banner-renderer,#masthead-ad,#player-ads,.ytd-ad-slot-renderer{display:none!important;}';
    (document.head || document.documentElement).appendChild(ytStyle);
    window.__siftYtAdInterval = setInterval(function(){
      var btn = document.querySelector('.ytp-skip-ad-button,.ytp-ad-skip-button');
      if (btn) { btn.click(); return; }
      var v = document.querySelector('video');
      if (v && document.querySelector('.ad-showing') && isFinite(v.duration)) v.currentTime = v.duration;
    }, 400);
  }

  function applyTransform(v, state) {
    var sx = (state.flip ? -1 : 1) * state.scale;
    var sy = state.scale;
    v.style.transform = (state.rot === 0 && !state.flip && Math.abs(state.scale - 1) < 0.01)
      ? ''
      : 'rotate(' + state.rot + 'deg) scale(' + sx.toFixed(2) + ',' + sy.toFixed(2) + ')';
  }

  function addControls(v) {
    if (v.__siftVC) return;
    v.__siftVC = true;
    var state = { rot: 0, flip: false, scale: 1.0 };
    var bar = document.createElement('div');
    bar.className = 'sift-video-bar';
    bar.style.cssText = 'position:absolute;top:6px;left:6px;right:6px;display:flex;flex-wrap:wrap;gap:4px;padding:4px 6px;background:rgba(0,0,0,.62);border-radius:8px;z-index:2147483640;opacity:0;transition:opacity .18s;pointer-events:auto;';

    function btn(t, fn) {
      var b = document.createElement('button');
      b.type = 'button';
      b.textContent = t;
      b.onclick = function(e){ e.stopPropagation(); fn.call(b); };
      b.style.cssText = 'background:rgba(255,255,255,.16);color:#fff;border:none;border-radius:5px;padding:3px 7px;cursor:pointer;font:600 11px system-ui;';
      return b;
    }

    [0.5, 1, 1.5, 2, 3].forEach(function(s){
      bar.appendChild(btn(s + 'x', function(){ v.playbackRate = s; }));
    });
    bar.appendChild(btn('Loop', function(){ v.loop = !v.loop; this.style.background = v.loop ? '#0a84ff' : 'rgba(255,255,255,.16)'; }));
    bar.appendChild(btn('Flip', function(){ state.flip = !state.flip; applyTransform(v, state); }));
    bar.appendChild(btn('Rotate', function(){ state.rot = (state.rot + 90) % 360; applyTransform(v, state); }));
    bar.appendChild(btn('Zoom+', function(){ state.scale = Math.min(2.5, state.scale + 0.15); applyTransform(v, state); }));
    bar.appendChild(btn('Reset', function(){ state.rot = 0; state.flip = false; state.scale = 1.0; applyTransform(v, state); v.playbackRate = 1; }));
    bar.appendChild(btn('⬇ Save', function(){
      var src = v.currentSrc || (v.querySelector('source') || {}).src || '';
      if (!src || src.indexOf('blob:') === 0) {
        alert('This video uses an encrypted/segmented MSE stream (blob:), so direct single-file download is unavailable.');
        return;
      }
      var a = document.createElement('a');
      a.href = src; a.download = 'video'; a.target = '_blank';
      a.click();
    }));

    var wrap = v.parentElement;
    if (wrap) {
      if (getComputedStyle(wrap).position === 'static') wrap.style.position = 'relative';
      wrap.appendChild(bar);
      wrap.addEventListener('mouseenter', function(){ bar.style.opacity = '1'; });
      wrap.addEventListener('mouseleave', function(){ bar.style.opacity = '0'; });
    }
  }

  document.querySelectorAll('video').forEach(addControls);
  var obs = new MutationObserver(function(muts){
    muts.forEach(function(m){
      m.addedNodes.forEach(function(n){
        if (n.tagName === 'VIDEO') addControls(n);
        if (n.querySelectorAll) n.querySelectorAll('video').forEach(addControls);
      });
    });
  });
  obs.observe(document.documentElement, { childList: true, subtree: true });
  window.__siftVideoSuiteObs = obs;
})();";

        private const string VideoSuiteDisable = @"
(function(){
  if (window.__siftVideoSuiteObs) { window.__siftVideoSuiteObs.disconnect(); delete window.__siftVideoSuiteObs; }
  if (window.__siftYtAdInterval) { clearInterval(window.__siftYtAdInterval); delete window.__siftYtAdInterval; }
  var s = document.getElementById('sift-yt-ads'); if (s) s.remove();
  document.querySelectorAll('.sift-video-bar').forEach(function(b){ b.remove(); });
  document.querySelectorAll('video').forEach(function(v){ v.__siftVC = false; v.style.transform = ''; });
  window.__siftVideoSuite = false;
})();";

        // ─────────────────────────────────────────────────────────────────
        //  8. Privacy Guard (Cosmetic AdBlocker + ClearURLs)
        // ─────────────────────────────────────────────────────────────────
        private const string PrivacyGuardEnable = @"
(function(){
  'use strict';
  if (window.__siftPrivGuard) return;
  window.__siftPrivGuard = true;

  var AD_SEL = [
    '.adsbygoogle','ins.adsbygoogle','[id^=""google_ads_""]','[id^=""div-gpt-ad""]',
    '[id^=""taboola-""]','#taboola-below-article',
    '.ad-slot','.ad-slot-container','.ad-leaderboard','.ad-billboard',
    '.ad-unit','.adunit','.adslot','.dfp-ad','.gpt-ad',
    '.sponsored-post','.promoted-tweet','.ad-wrapper','.advertisement',
    '[aria-label=""Advertisement""]'
  ];
  var style = document.createElement('style');
  style.id = 'sift-privacy-guard';
  style.textContent = AD_SEL.join(',') + '{ display:none !important; }';
  (document.head || document.documentElement).appendChild(style);

  function sweepAds() {
    AD_SEL.forEach(function(sel){
      try { document.querySelectorAll(sel).forEach(function(el){ el.style.display = 'none'; }); } catch(_) {}
    });
  }
  sweepAds();
  var adObs = new MutationObserver(sweepAds);
  adObs.observe(document.documentElement, { childList: true, subtree: true });
  window.__siftAdObs = adObs;

  if (!window.__siftClearUrlHook) {
    window.__siftClearUrlHook = true;
    var TRACK_PARAMS = ['utm_source','utm_medium','utm_campaign','utm_term','utm_content',
      'fbclid','gclid','gclsrc','dclid','zanpid','igshid','mc_eid','oly_enc_id',
      '_openstat','hmb_campaign','mkt_tok','trk','ocid','cmpid','ef_id','_hsenc','_hsmi'];
    document.addEventListener('click', function(e){
      if (!window.__siftPrivGuard) return;
      var a = e.target && e.target.closest ? e.target.closest('a[href]') : null;
      if (!a) return;
      try {
        var u = new URL(a.href);
        var changed = false;
        TRACK_PARAMS.forEach(function(p){ if (u.searchParams.has(p)) { u.searchParams.delete(p); changed = true; } });
        if (changed) a.href = u.href;
      } catch(_) {}
    }, true);
  }
})();";

        private const string PrivacyGuardDisable = @"
(function(){
  if (window.__siftAdObs) { window.__siftAdObs.disconnect(); delete window.__siftAdObs; }
  var s = document.getElementById('sift-privacy-guard'); if (s) s.remove();
  window.__siftPrivGuard = false;
})();";

        // ─────────────────────────────────────────────────────────────────
        //  9. Adaptive Tab Bar Colour
        // ─────────────────────────────────────────────────────────────────
        private const string AdaptiveColorEnable = @"
(function(){
  'use strict';
  if (window.__siftAdaptColor) return;
  window.__siftAdaptColor = true;
  function readAndPost() {
    var meta = document.querySelector('meta[name=""theme-color""]');
    var color = (meta && meta.content) ? meta.content.trim() : '';
    try { window.chrome.webview.postMessage({ type: 'adaptive-color', color: color }); } catch(_) {}
  }
  readAndPost();
  var obs = new MutationObserver(readAndPost);
  obs.observe(document.head || document.documentElement, { childList: true, subtree: true, attributes: true, attributeFilter: ['content'] });
  window.__siftAdaptColorObs = obs;
})();";

        private const string AdaptiveColorDisable = @"
(function(){
  if (window.__siftAdaptColorObs) { window.__siftAdaptColorObs.disconnect(); delete window.__siftAdaptColorObs; }
  window.__siftAdaptColor = false;
  try { window.chrome.webview.postMessage({ type: 'adaptive-color', color: '' }); } catch(_) {}
})();";

        // ─────────────────────────────────────────────────────────────────
        //  Registry
        // ─────────────────────────────────────────────────────────────────
        private static List<ExtensionDef> BuildAll() => new List<ExtensionDef>
        {
            new ExtensionDef(
                "immersive-translate",
                "Immersive Translate",
                "Bilingual paragraph overlay, selection bubble, full-page translation, and Ctrl+Shift+T input translation.",
                "Translate", "🌐", false,
                ImmersiveTranslateEnable, ImmersiveTranslateDisable,
                runOnNavigate: true, hasLauncher: true),

            new ExtensionDef(
                "image-lens",
                "Image Lens & OCR",
                "Drag-to-OCR region text extractor plus Google Lens visual lookup (Alt+Right-Click any image or pick).",
                "Utility", "🔍", false,
                ImageLensEnable, ImageLensDisable,
                runOnNavigate: true, hasLauncher: true),

            new ExtensionDef(
                "pdf-epub",
                "PDF & EPUB Reader",
                "In-browser PDF search/print toolbar and automatic .epub link reader launch.",
                "Reading", "📖", false,
                PdfEpubEnable, PdfEpubDisable,
                runOnNavigate: true, hasLauncher: false),

            new ExtensionDef(
                "keepa",
                "Keepa – Price Tracker",
                "Adds price-history charts and deal alert links directly onto Amazon product pages.",
                "Shopping", "📈", false,
                KeepaEnable, KeepaDisable,
                runOnNavigate: true, hasLauncher: false),

            new ExtensionDef(
                "focus-hub",
                "Focus & Notes Hub",
                "Floating Pomodoro interval timer, per-site time tracker, and source-linked quick notes.",
                "Productivity", "🎯", false,
                FocusHubEnable, FocusHubDisable,
                runOnNavigate: false, hasLauncher: true),

            new ExtensionDef(
                "display-controls",
                "Page Display Controls",
                "Brightness, contrast & saturation sliders (20–200%) plus Dark Reader, saved automatically.",
                "Appearance", "🎨", false,
                DisplayControlsEnable, DisplayControlsDisable,
                runOnNavigate: true, hasLauncher: true, navigateScript: DisplayFilterApplyScript),

            new ExtensionDef(
                "video-suite",
                "Video Suite",
                "Speed (0.5x–3x), loop, flip, rotate, zoom, video download & YouTube ad skipper.",
                "Media", "▶️", false,
                VideoSuiteEnable, VideoSuiteDisable,
                runOnNavigate: true, hasLauncher: false),

            new ExtensionDef(
                "privacy-guard",
                "Privacy Guard",
                "Cosmetic ad blocker (AdGuard selectors) + ClearURLs link tracking parameter stripper.",
                "Privacy", "🛡️", false,
                PrivacyGuardEnable, PrivacyGuardDisable,
                runOnNavigate: true, hasLauncher: false),

            new ExtensionDef(
                "adaptive-color",
                "Adaptive Tab Colour",
                "Reads each site's theme-color metadata and tints Sift's top bar to match.",
                "Appearance", "🎨", false,
                AdaptiveColorEnable, AdaptiveColorDisable,
                runOnNavigate: true, hasLauncher: false),
        };

        // ─────────────────────────────────────────────────────────────────
        //  State & script helpers
        // ─────────────────────────────────────────────────────────────────

        public static ExtensionDef FindById(string extId)
        {
            if (string.IsNullOrWhiteSpace(extId)) return null;
            foreach (var ext in All)
                if (string.Equals(ext.Id, extId, StringComparison.OrdinalIgnoreCase))
                    return ext;
            return null;
        }

        public static bool IsEnabled(string extId, AppSettings settings)
        {
            if (settings?.ExtensionStates != null &&
                settings.ExtensionStates.TryGetValue(extId, out bool val))
            {
                return val;
            }
            var def = FindById(extId);
            return def != null && def.DefaultOn;
        }

        public static void SetEnabled(string extId, bool enabled, AppSettings settings)
        {
            if (settings == null || string.IsNullOrWhiteSpace(extId)) return;
            if (settings.ExtensionStates == null)
                settings.ExtensionStates = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            settings.ExtensionStates[extId] = enabled;
        }

        public static int CountEnabled(AppSettings settings)
        {
            int count = 0;
            foreach (var ext in All)
                if (IsEnabled(ext.Id, settings)) count++;
            return count;
        }

        /// <summary>
        /// Combines navigation scripts for all active extensions with RunOnNavigate = true.
        /// </summary>
        public static string BuildNavigationScript(AppSettings settings)
        {
            var sb = new StringBuilder();
            foreach (var ext in All)
            {
                if (ext.RunOnNavigate && IsEnabled(ext.Id, settings))
                {
                    sb.AppendLine("// === " + ext.Name + " ===");
                    sb.AppendLine(ext.NavigateScript);
                }
            }
            return sb.ToString();
        }
    }
}
