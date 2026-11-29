using Sift.Models;

namespace Sift.Core
{
    /// <summary>
    /// Isolated page helpers: credential bridge, Picture-in-Picture, link Peek,
    /// YouTube 4K resource-efficiency mode, and media play/pause control.
    /// </summary>
    public static class PageHelpers
    {
        public const string CredentialBridgeScript = @"
(function(){
  'use strict';
  if (window.__siftCredBridge) return;
  window.__siftCredBridge = true;
  if (!/^https?:$/.test(location.protocol)) return;

  function findCredentials(root) {
    var pw = root.querySelector('input[type=""password""]');
    if (!pw || !pw.value) return null;
    var form = pw.form || root;
    var userInput = form.querySelector('input[type=""email""],input[type=""text""],input[autocomplete*=""username""],input[name*=""user"" i],input[name*=""email"" i]');
    return {
      host: location.hostname,
      isHttp: location.protocol === 'http:',
      username: userInput ? (userInput.value || '').trim() : '',
      password: pw.value
    };
  }

  document.addEventListener('submit', function(e) {
    try {
      var creds = findCredentials(e.target || document);
      if (creds && creds.password) {
        window.chrome.webview.postMessage({
          type: 'vault-submit',
          host: creds.host,
          isHttp: creds.isHttp,
          username: creds.username,
          password: creds.password
        });
      }
    } catch(_) {}
  }, true);

  document.addEventListener('focusin', function(e) {
    var el = e.target;
    if (!el || el.tagName !== 'INPUT') return;
    var t = (el.type || '').toLowerCase();
    if (t === 'password' || t === 'email' || (t === 'text' && (el.autocomplete === 'username' || /user|login|email/i.test(el.name || el.id || '')))) {
      window.__siftLastAuthInput = el;
      window.chrome.webview.postMessage({
        type: 'vault-focus',
        host: location.hostname,
        isHttp: location.protocol === 'http:'
      });
    }
  }, true);

  window.__siftFillCredential = function(username, password) {
    var target = window.__siftLastAuthInput || document.querySelector('input[type=""password""]');
    var form = (target && target.form) || document;
    var userInput = form.querySelector('input[type=""email""],input[autocomplete*=""username""],input[name*=""user"" i],input[name*=""email"" i],input[type=""text""]');
    var passInput = form.querySelector('input[type=""password""]');
    function setVal(inp, val) {
      if (!inp || !val) return;
      var desc = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value');
      if (desc && desc.set) desc.set.call(inp, val);
      else inp.value = val;
      inp.dispatchEvent(new Event('input', { bubbles: true }));
      inp.dispatchEvent(new Event('change', { bubbles: true }));
    }
    if (userInput && username) setVal(userInput, username);
    if (passInput && password) setVal(passInput, password);
  };
})();";

        public static string GetPeekScript(PeekModifierKind mod)
        {
            string cond = mod switch
            {
                PeekModifierKind.AltShift => "e.altKey && e.shiftKey && !e.ctrlKey && !e.metaKey",
                PeekModifierKind.CtrlShift => "(e.ctrlKey || e.metaKey) && e.shiftKey && !e.altKey",
                _ => "e.shiftKey && !e.altKey && !e.ctrlKey && !e.metaKey"
            };
            return @"
(function(){
  'use strict';
  if (window.__siftPeekInstalled) return;
  window.__siftPeekInstalled = true;
  document.addEventListener('click', function(e) {
    if (e.button !== 0) return;
    if (!(" + cond + @")) return;
    var a = e.target && e.target.closest ? e.target.closest('a[href]') : null;
    if (!a) return;
    var href = a.href;
    if (!href || !/^https?:/i.test(href)) return;
    e.preventDefault();
    e.stopPropagation();
    window.chrome.webview.postMessage({ type: 'peek-link', url: href });
  }, true);
})();";
        }

        public static string GetYouTubeEfficiencyScript(bool enabled)
        {
            return @"
(function(){
  'use strict';
  var on = " + (enabled ? "true" : "false") + @";
  if (!/(^|\.)youtube\.com$/i.test(location.hostname)) return;
  var id = 'sift-yt-eff';
  var existing = document.getElementById(id);
  if (!on) { if (existing) existing.remove(); return; }
  if (!existing) {
    var st = document.createElement('style');
    st.id = id;
    // Strip GPU-heavy ambient blur glow, animated thumbnails, and blur filters during 4K playback
    st.textContent = '#cinematics, ytd-cinematic-container-renderer, #cinematics-container, .ytp-ce-element-shadow { display: none !important; }' +
      'ytd-moving-thumbnail-renderer #mouseover-overlay, ytd-thumbnail img.yt-core-image { transition: none !important; animation: none !important; }' +
      '#masthead-container.ytd-app, ytd-watch-flexy #chat { backdrop-filter: none !important; }';
    (document.head || document.documentElement).appendChild(st);
  }
})();";
        }

        public const string PictureInPictureScript = @"
(function(){
  'use strict';
  var videos = Array.prototype.slice.call(document.querySelectorAll('video'));
  if (!videos.length) return 'none';
  videos.sort(function(a, b){
    var ap = !a.paused ? 1 : 0, bp = !b.paused ? 1 : 0;
    if (ap !== bp) return bp - ap;
    return (b.clientWidth * b.clientHeight) - (a.clientWidth * a.clientHeight);
  });
  var v = videos[0];
  if (document.pictureInPictureElement) {
    document.exitPictureInPicture().catch(function(){});
    return 'exited';
  }
  if (v && typeof v.requestPictureInPicture === 'function') {
    v.requestPictureInPicture().catch(function(){});
    return 'requested';
  }
  return 'unsupported';
})();";

        public const string EnterPipIfPlayingScript = @"
(function(){
  'use strict';
  if (document.pictureInPictureElement) return 'already';
  var videos = Array.prototype.slice.call(document.querySelectorAll('video'));
  for (var i = 0; i < videos.length; i++) {
    var v = videos[i];
    if (!v.paused && !v.ended && v.readyState > 2 && typeof v.requestPictureInPicture === 'function') {
      v.requestPictureInPicture().catch(function(){});
      return 'entered';
    }
  }
  return 'none';
})();";

        public const string ToggleMediaPlaybackScript = @"
(function(){
  'use strict';
  var list = Array.prototype.slice.call(document.querySelectorAll('video, audio'));
  if (!list.length) return 'none';
  var active = list.find(function(m){ return !m.paused; }) || list[0];
  if (active.paused) { active.play().catch(function(){}); return 'playing'; }
  active.pause();
  return 'paused';
})();";
    }
}
