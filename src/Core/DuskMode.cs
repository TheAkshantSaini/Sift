using System;
using Sift.Models;

namespace Sift.Core
{
    /// <summary>
    /// Adaptive per-site dark mode for sites that stay bright in Dark appearance.
    /// Measures page luminance before injecting an image-safe dark theme.
    /// </summary>
    public static class DuskMode
    {
        public static bool ShouldApply(string url, bool tabForced, AppSettings settings, bool frameIsDark)
        {
            if (tabForced) return true;
            if (!frameIsDark || settings == null || !settings.DuskEnabled) return false;
            string host = ShieldBlocker.ExtractNormalizedHost(url);
            if (string.IsNullOrEmpty(host)) return false;
            bool overrideVal;
            if (settings.DuskHostOverrides != null && settings.DuskHostOverrides.TryGetValue(host, out overrideVal))
                return overrideVal;
            return true;
        }

        public static string GetApplyScript(bool on, bool force)
        {
            return @"
(function(){
  'use strict';
  var on = " + (on ? "true" : "false") + @";
  var force = " + (force ? "true" : "false") + @";
  var id = 'sift-dusk-css';
  function remove() {
    var el = document.getElementById(id);
    if (el) el.remove();
  }
  if (!on) { remove(); return; }

  function looksAlreadyDark() {
    if (force) return false;
    try {
      var bg = getComputedStyle(document.body || document.documentElement).backgroundColor;
      var m = bg && bg.match(/rgba?\((\d+),\s*(\d+),\s*(\d+)(?:,\s*([\d.]+))?\)/);
      if (!m) return false;
      var a = m[4] === undefined ? 1 : parseFloat(m[4]);
      if (a < 0.2) return false;
      var lum = (0.2126 * parseInt(m[1],10) + 0.7152 * parseInt(m[2],10) + 0.0722 * parseInt(m[3],10)) / 255;
      return lum < 0.35;
    } catch(e) { return false; }
  }

  function apply() {
    if (document.getElementById('sift-reader')) return;
    if (looksAlreadyDark()) { remove(); return; }
    var el = document.getElementById(id);
    if (!el) {
      el = document.createElement('style');
      el.id = id;
      el.textContent = 'html{background:#111!important;filter:invert(0.90) hue-rotate(180deg)!important;}' +
        'img,video,picture,canvas,svg,[style*=""background-image""],iframe{filter:invert(1) hue-rotate(180deg)!important;}';
      (document.head || document.documentElement).appendChild(el);
    }
  }
  if (document.body) apply();
  else document.addEventListener('DOMContentLoaded', apply, { once: true });
})();";
        }
    }
}
