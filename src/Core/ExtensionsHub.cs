using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Sift.Models;

namespace Sift.Core
{
    /// <summary>
    /// Built-in Addons catalog and lightweight WebView2 script builders.
    /// Active working addons: Page Display, Image Lens & OCR, and PiP Suite.
    /// Upcoming addons are listed cleanly for future releases.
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
            public bool IsUpcoming { get; }

            public ExtensionDef(
                string id,
                string name,
                string description,
                string category,
                string icon,
                bool isUpcoming = false)
            {
                Id = id;
                Name = name;
                Description = description;
                Category = category;
                Icon = icon;
                IsUpcoming = isUpcoming;
            }
        }

        public static readonly IReadOnlyList<ExtensionDef> WorkingAddons = new List<ExtensionDef>
        {
            new ExtensionDef(
                "page-display",
                "Page Display",
                "Brightness, contrast & saturation sliders plus Dark Reader for every site.",
                "Appearance",
                "🎨",
                isUpcoming: false),

            new ExtensionDef(
                "image-lens",
                "Image Lens & OCR",
                "Drag-to-OCR region text extractor and Google Lens reverse image lookup.",
                "Utility",
                "🔍",
                isUpcoming: false),

            new ExtensionDef(
                "pip-suite",
                "PiP Suite",
                "Float video into PiP, Auto PiP on tab switch, 90° rotation & live playback speed.",
                "Media",
                "📺",
                isUpcoming: false),
        };

        public static readonly IReadOnlyList<ExtensionDef> UpcomingAddons = new List<ExtensionDef>
        {
            new ExtensionDef(
                "immersive-translate",
                "Immersive Translate",
                "Bilingual webpage, document, selection & subtitle translation.",
                "Translate",
                "🌐",
                isUpcoming: true),

            new ExtensionDef(
                "epub-reader",
                "EPUB Reader",
                "Customizable in-browser .epub book reader with chapters & themes.",
                "Reading",
                "📖",
                isUpcoming: true),

            new ExtensionDef(
                "keepa",
                "Keepa Price Tracker",
                "Amazon price history charts & target price-drop alerts.",
                "Shopping",
                "📈",
                isUpcoming: true),

            new ExtensionDef(
                "focus-pomodoro",
                "Focus & Pomodoro",
                "Work/break Pomodoro interval timer & per-task time tracking.",
                "Productivity",
                "🍅",
                isUpcoming: true),

            new ExtensionDef(
                "notes",
                "Notes",
                "Source-linked quick notes and web clips saved alongside pages.",
                "Productivity",
                "📝",
                isUpcoming: true),
        };

        private static readonly IReadOnlyList<ExtensionDef> _all = BuildAll();
        public static IReadOnlyList<ExtensionDef> All => _all;

        private static List<ExtensionDef> BuildAll()
        {
            var list = new List<ExtensionDef>(WorkingAddons.Count + UpcomingAddons.Count);
            list.AddRange(WorkingAddons);
            list.AddRange(UpcomingAddons);
            return list;
        }

        public static ExtensionDef FindById(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            foreach (var item in All)
                if (string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase))
                    return item;
            return null;
        }

        public static bool HasActiveDisplayOverrides(AppSettings s)
        {
            if (s == null) return false;
            return s.DisplayBrightness != 100 ||
                   s.DisplayContrast != 100 ||
                   s.DisplaySaturation != 100 ||
                   s.DisplayDarkReader;
        }

        public static string BuildDisplayScript(AppSettings s)
        {
            int b = s != null ? Math.Max(20, Math.Min(180, s.DisplayBrightness)) : 100;
            int c = s != null ? Math.Max(50, Math.Min(200, s.DisplayContrast)) : 100;
            int sat = s != null ? Math.Max(0, Math.Min(200, s.DisplaySaturation)) : 100;
            bool dark = s != null && s.DisplayDarkReader;

            return @"
(function(){
  'use strict';
  var b = " + b + @", c = " + c + @", sat = " + sat + @", dark = " + (dark ? "true" : "false") + @";
  var f = 'brightness(' + b + '%) contrast(' + c + '%) saturate(' + sat + '%)';
  var darkEl = document.getElementById('sift-display-dark');
  if (dark) {
    document.documentElement.style.filter = '';
    if (!darkEl) {
      darkEl = document.createElement('style');
      darkEl.id = 'sift-display-dark';
      (document.head || document.documentElement).appendChild(darkEl);
    }
    darkEl.textContent = 'html{background:#111!important;filter:invert(0.90) hue-rotate(180deg) ' + f + '!important;}img,video,picture,canvas,svg,iframe{filter:invert(1) hue-rotate(180deg)!important;}';
  } else {
    if (darkEl) darkEl.remove();
    document.documentElement.style.filter = (b === 100 && c === 100 && sat === 100) ? '' : f;
  }
})();";
        }

        public static string GetOcrRegionScript(bool isDark)
        {
            string cardBg = isDark ? "rgba(32,32,36,0.96)" : "rgba(250,250,252,0.96)";
            string cardFg = isDark ? "#F3F4F6" : "#18181B";
            string border = isDark ? "rgba(255,255,255,0.16)" : "rgba(0,0,0,0.14)";
            string boxBg = isDark ? "rgba(255,255,255,0.08)" : "rgba(0,0,0,0.05)";
            string btnBg = isDark ? "rgba(255,255,255,0.14)" : "rgba(0,0,0,0.08)";

            return @"
(function(){
  'use strict';
  var oldOverlay = document.getElementById('sift-ocr-marquee-wrap');
  if (oldOverlay) oldOverlay.remove();

  function extractTextInRect(rx1, ry1, rx2, ry2) {
    var out = [];
    var walker = document.createTreeWalker(document.body || document.documentElement, NodeFilter.SHOW_TEXT, null);
    var node;
    while ((node = walker.nextNode())) {
      if (!node.nodeValue || !node.nodeValue.trim()) continue;
      var p = node.parentElement;
      if (!p || p.closest('#sift-ocr-result,#sift-ocr-marquee-wrap')) continue;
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

  function showResult(rx, ry, extractedText, imgSrc) {
    var old = document.getElementById('sift-ocr-result');
    if (old) old.remove();
    var card = document.createElement('div');
    card.id = 'sift-ocr-result';
    card.style.cssText = 'position:fixed;left:' + Math.min(window.innerWidth - 340, Math.max(12, rx)) + 'px;top:' + Math.min(window.innerHeight - 230, Math.max(12, ry)) + 'px;width:320px;background:" + cardBg + @";color:" + cardFg + @";backdrop-filter:blur(12px);border-radius:12px;padding:12px;z-index:2147483647;font:12.5px ""Segoe UI Variable Text"",system-ui;box-shadow:0 8px 28px rgba(0,0,0,.45);border:1px solid " + border + @";';

    var hdr = document.createElement('div');
    hdr.style.cssText = 'display:flex;justify-content:space-between;align-items:center;margin-bottom:8px;font-weight:600;';
    hdr.textContent = 'Extracted Text & Lens';
    var closeBtn = document.createElement('button');
    closeBtn.textContent = '✕';
    closeBtn.style.cssText = 'background:" + btnBg + @";color:" + cardFg + @";border:none;border-radius:6px;padding:2px 7px;cursor:pointer;font:600 11px system-ui;';
    closeBtn.onclick = function(){ card.remove(); };
    hdr.appendChild(closeBtn);
    card.appendChild(hdr);

    var ta = document.createElement('textarea');
    ta.value = extractedText || '(No selectable DOM text found here — use Google Lens below for image or video text.)';
    ta.style.cssText = 'width:100%;height:92px;background:" + boxBg + @";color:" + cardFg + @";border:1px solid " + border + @";border-radius:8px;padding:7px;font:12px system-ui;resize:vertical;box-sizing:border-box;';
    card.appendChild(ta);

    var row = document.createElement('div');
    row.style.cssText = 'display:flex;gap:8px;margin-top:8px;';
    function mkBtn(lbl, fn) {
      var b = document.createElement('button');
      b.textContent = lbl;
      b.style.cssText = 'background:" + btnBg + @";color:" + cardFg + @";border:none;border-radius:7px;padding:5px 10px;cursor:pointer;font:600 11.5px system-ui;';
      b.onclick = fn;
      return b;
    }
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

  var overlay = document.createElement('div');
  overlay.id = 'sift-ocr-marquee-wrap';
  overlay.style.cssText = 'position:fixed;top:0;left:0;width:100vw;height:100vh;z-index:2147483645;cursor:crosshair;background:rgba(0,0,0,.14);';
  var sel = document.createElement('div');
  sel.style.cssText = 'position:fixed;border:2px dashed #3B82F6;background:rgba(59,130,246,.14);pointer-events:none;z-index:2147483646;display:none;';
  overlay.appendChild(sel);
  document.documentElement.appendChild(overlay);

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
    overlay.remove();
    if (x2 - x1 < 10 || y2 - y1 < 10) return;
    var el = document.elementFromPoint((x1 + x2) / 2, (y1 + y2) / 2);
    var img = el && el.tagName === 'IMG' ? (el.currentSrc || el.src) : '';
    var txt = extractTextInRect(x1, y1, x2, y2);
    showResult(x1, y2 + 8, txt, img);
  };
  document.addEventListener('keydown', function esc(e){
    if (e.key === 'Escape') { overlay.remove(); document.removeEventListener('keydown', esc); }
  });
})();";
        }

        public const string PickImageLensScript = @"
(function(){
  'use strict';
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
})();";

        public const string LensAltRightClickHookScript = @"
(function(){
  'use strict';
  if (window.__siftLensAltHook) return;
  window.__siftLensAltHook = true;
  document.addEventListener('contextmenu', function(e){
    if (!e.altKey) return;
    var img = e.target && e.target.closest ? e.target.closest('img') : null;
    if (!img) return;
    var src = img.currentSrc || img.src;
    if (src && /^https?:/i.test(src)) {
      e.preventDefault();
      window.open('https://lens.google.com/uploadbyurl?url=' + encodeURIComponent(src), '_blank');
    }
  }, true);
})();";

        /// <summary>
        /// Updates rotation (0/90/180/270) and speed on the primary video (including inside Document PiP if active)
        /// and optionally toggles Picture-in-Picture mode.
        /// </summary>
        public static string GetPipControlScript(bool togglePip, int rotationDeg, double speed)
        {
            int rot = ((rotationDeg % 360) + 360) % 360;
            string speedStr = Math.Max(0.5, Math.Min(4.0, speed)).ToString("0.##", CultureInfo.InvariantCulture);

            return @"
(function(){
  'use strict';
  var togglePip = " + (togglePip ? "true" : "false") + @";
  var rot = " + rot + @";
  var spd = " + speedStr + @";

  function findPrimaryVideo() {
    if (window.__siftPipVideo && document.contains(window.__siftPipVideo)) return window.__siftPipVideo;
    if (window.__siftDocPipWin && !window.__siftDocPipWin.closed && window.__siftDocPipVideo) return window.__siftDocPipVideo;
    var videos = Array.prototype.slice.call(document.querySelectorAll('video'));
    if (!videos.length) return null;
    videos.sort(function(a, b){
      var ap = !a.paused ? 1 : 0, bp = !b.paused ? 1 : 0;
      if (ap !== bp) return bp - ap;
      return (b.clientWidth * b.clientHeight) - (a.clientWidth * a.clientHeight);
    });
    return videos[0];
  }

  function applyProps(v) {
    if (!v) return;
    try { v.playbackRate = spd; } catch(_) {}
    v.style.transition = 'transform 0.18s ease';
    if (rot === 0) {
      v.style.transform = '';
    } else if (rot === 90 || rot === 270) {
      var rw = v.clientWidth || 16, rh = v.clientHeight || 9;
      var fit = Math.min(1, rh / Math.max(1, rw));
      v.style.transform = 'rotate(' + rot + 'deg) scale(' + fit.toFixed(3) + ')';
    } else {
      v.style.transform = 'rotate(' + rot + 'deg)';
    }
  }

  var v = findPrimaryVideo();
  if (!v) return 'none';
  window.__siftPipVideo = v;
  applyProps(v);

  if (!togglePip) return 'updated';

  // Close active Document PiP if open
  if (window.__siftDocPipWin && !window.__siftDocPipWin.closed) {
    try { window.__siftDocPipWin.close(); } catch(_) {}
    return 'exited';
  }
  // Close standard PiP if open
  if (document.pictureInPictureElement) {
    document.exitPictureInPicture().catch(function(){});
    return 'exited';
  }

  // If rotated and Document PiP is supported, float the styled video inside Document PiP so rotation renders in PiP
  if (rot !== 0 && window.documentPictureInPicture && typeof window.documentPictureInPicture.requestWindow === 'function') {
    var origParent = v.parentNode;
    var placeholder = document.createElement('div');
    placeholder.style.cssText = 'width:' + (v.clientWidth || 320) + 'px;height:' + (v.clientHeight || 180) + 'px;background:#000;display:flex;align-items:center;justify-content:center;color:#aaa;font:12px system-ui;';
    placeholder.textContent = 'Playing in PiP';
    var origNext = v.nextSibling;

    window.documentPictureInPicture.requestWindow({
      width: Math.max(320, v.clientWidth || 480),
      height: Math.max(220, v.clientHeight || 280)
    }).then(function(pipWin){
      window.__siftDocPipWin = pipWin;
      window.__siftDocPipVideo = v;
      pipWin.document.body.style.cssText = 'margin:0;background:#000;display:flex;align-items:center;justify-content:center;width:100vw;height:100vh;overflow:hidden;';
      if (origParent) origParent.insertBefore(placeholder, origNext);
      pipWin.document.body.appendChild(v);
      v.style.maxWidth = '100vw';
      v.style.maxHeight = '100vh';
      applyProps(v);
      pipWin.addEventListener('pagehide', function(){
        v.style.maxWidth = '';
        v.style.maxHeight = '';
        if (placeholder.parentNode) placeholder.parentNode.replaceChild(v, placeholder);
        else if (origParent) origParent.appendChild(v);
        window.__siftDocPipWin = null;
        window.__siftDocPipVideo = null;
        applyProps(v);
      });
    }).catch(function(){
      if (typeof v.requestPictureInPicture === 'function') {
        v.requestPictureInPicture().catch(function(){});
      }
    });
    return 'requested-docpip';
  }

  if (typeof v.requestPictureInPicture === 'function') {
    v.requestPictureInPicture().catch(function(){});
    return 'requested';
  }
  return 'unsupported';
})();";
        }

        public static string BuildNavigationScript(AppSettings settings)
        {
            var sb = new StringBuilder();
            if (HasActiveDisplayOverrides(settings))
            {
                sb.AppendLine(BuildDisplayScript(settings));
            }
            sb.AppendLine(LensAltRightClickHookScript);
            return sb.ToString();
        }
    }
}
