using System;
using System.Collections.Generic;
using Sift.Models;

namespace Sift.Core
{
    /// <summary>
    /// Built-in network-level ad and tracker blocker plus cosmetic ad-slot cleanup
    /// and YouTube ad-schedule mitigation. First-party resources are never blocked.
    /// </summary>
    public static class ShieldBlocker
    {
        private static readonly string[] BlockedThirdPartyDomains =
        {
            "doubleclick.net", "googlesyndication.com", "googleadservices.com",
            "googletagservices.com", "google-analytics.com", "googletagmanager.com",
            "adservice.google.com", "amazon-adsystem.com", "adnxs.com", "adsrvr.org",
            "criteo.com", "criteo.net", "taboola.com", "outbrain.com",
            "rubiconproject.com", "pubmatic.com", "openx.net", "casalemedia.com",
            "smartadserver.com", "sharethrough.com", "indexww.com", "bidswitch.net",
            "33across.com", "teads.tv", "moatads.com", "adroll.com",
            "scorecardresearch.com", "quantserve.com", "chartbeat.com",
            "hotjar.com", "mouseflow.com", "fullstory.com", "clarity.ms",
            "mixpanel.com", "amplitude.com", "segment.com", "segment.io",
            "branch.io", "appsflyer.com", "adjust.com", "analytics.tiktok.com",
            "connect.facebook.net", "ads-twitter.com", "analytics.twitter.com",
            "intergient.com", "btloader.com", "ad-delivery.net", "mentorsticks.com",
            "dns-finder.com", "confiant-integrations.net", "cloudflareinsights.com"
        };

        private static readonly string[] CosmeticSelectors =
        {
            ".adsbygoogle", "ins.adsbygoogle", "[id^=\"google_ads_\"]",
            "[id^=\"div-gpt-ad\"]", "[id^=\"taboola-\"]", "#taboola-below-article",
            "iframe[src*=\"doubleclick.net\"]", "iframe[src*=\"googlesyndication\"]",
            "iframe[src*=\"amazon-adsystem\"]",
            ".ad-slot", ".ad-slot-container", ".top-banner-ad-container",
            ".ad-leaderboard", ".ad-billboard", ".ad-giga", ".ad-mpu", ".ad-mrec",
            ".ad-unit", ".adunit", ".adslot", ".dfp-ad", ".gpt-ad", ".w_ad"
        };

        private static readonly HashSet<string> YouTubeHosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "youtube.com", "www.youtube.com", "m.youtube.com", "music.youtube.com",
            "youtube-nocookie.com", "www.youtube-nocookie.com"
        };

        public static bool IsActiveForPage(string pageUrl, AppSettings settings)
        {
            if (settings == null || !settings.ShieldEnabled) return false;
            string host = ExtractNormalizedHost(pageUrl);
            if (string.IsNullOrEmpty(host)) return false;
            return settings.ShieldPausedHosts == null ||
                   !settings.ShieldPausedHosts.Exists(h => string.Equals(h, host, StringComparison.OrdinalIgnoreCase));
        }

        public static bool ShouldBlockRequest(string requestUrl, string pageUrl, AppSettings settings)
        {
            if (!IsActiveForPage(pageUrl, settings)) return false;

            Uri reqUri, pageUri;
            if (!Uri.TryCreate(requestUrl, UriKind.Absolute, out reqUri)) return false;
            if (reqUri.Scheme != "http" && reqUri.Scheme != "https") return false;

            string reqHost = reqUri.Host.ToLowerInvariant();
            string pageHost = Uri.TryCreate(pageUrl, UriKind.Absolute, out pageUri)
                ? pageUri.Host.ToLowerInvariant()
                : "";

            // Never block first-party requests
            if (!string.IsNullOrEmpty(pageHost))
            {
                string reqReg = AddressParser.GetRegistrableDomain(reqHost);
                string pageReg = AddressParser.GetRegistrableDomain(pageHost);
                if (string.Equals(reqReg, pageReg, StringComparison.OrdinalIgnoreCase))
                {
                    // Special YouTube ad/log endpoints
                    if (YouTubeHosts.Contains(pageHost))
                    {
                        string path = reqUri.AbsolutePath;
                        if (path.StartsWith("/api/stats/ads", StringComparison.OrdinalIgnoreCase) ||
                            path.StartsWith("/pagead/", StringComparison.OrdinalIgnoreCase) ||
                            path.StartsWith("/ptracking", StringComparison.OrdinalIgnoreCase))
                        {
                            return true;
                        }
                    }
                    return false;
                }
            }

            // Allow ad_status.js on YouTube so YouTube's adblock wall probe sees google_ad_status
            if (!string.IsNullOrEmpty(pageHost) && YouTubeHosts.Contains(pageHost) &&
                reqHost.Equals("static.doubleclick.net", StringComparison.OrdinalIgnoreCase) &&
                reqUri.AbsolutePath.IndexOf("ad_status.js", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }

            foreach (string blocked in BlockedThirdPartyDomains)
            {
                if (reqHost == blocked || reqHost.EndsWith("." + blocked, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        public static string ExtractNormalizedHost(string rawUrl)
        {
            Uri uri;
            if (!Uri.TryCreate(rawUrl ?? "", UriKind.Absolute, out uri)) return "";
            if (uri.Scheme != "http" && uri.Scheme != "https") return "";
            return AddressParser.StripWww(uri.Host.ToLowerInvariant());
        }

        /// <summary>
        /// Document-start script that injects cosmetic ad-slot hiding and YouTube ad-schedule pruning.
        /// </summary>
        public static string GetDocumentStartScript()
        {
            string css = string.Join(",", CosmeticSelectors) + "{display:none!important;}";
            string redditCss = "shreddit-ad-post,shreddit-comments-page-ad,shreddit-sidebar-ad,shreddit-dynamic-ad-link,comment-tree-ad,.promotedlink{display:none!important;}";

            return @"
(function(){
  'use strict';
  if (window.__siftShieldApplied) return;
  window.__siftShieldApplied = true;
  if (!/^https?:$/.test(location.protocol)) return;

  function applyCosmetic() {
    if (window.__siftShieldDisabled) return;
    var css = " + ToJsString(css) + @";
    if (/(^|\.)reddit\.com$/i.test(location.hostname)) {
      css += " + ToJsString(redditCss) + @";
    }
    var s = document.getElementById('sift-shield-css');
    if (!s) {
      s = document.createElement('style');
      s.id = 'sift-shield-css';
      s.textContent = css;
      (document.head || document.documentElement).appendChild(s);
    }
  }

  window.__siftSetShield = function(on) {
    window.__siftShieldDisabled = !on;
    var s = document.getElementById('sift-shield-css');
    if (!on && s) s.remove();
    else if (on) applyCosmetic();
  };

  if (document.documentElement) applyCosmetic();
  else document.addEventListener('DOMContentLoaded', applyCosmetic, { once: true });

  var ytHosts = ['youtube.com','www.youtube.com','m.youtube.com','music.youtube.com','youtube-nocookie.com','www.youtube-nocookie.com'];
  if (ytHosts.indexOf(location.hostname) >= 0) {
    var adKeys = ['adPlacements', 'adSlots', 'playerAds', 'adBreakHeartbeatParams'];
    var ytMarks = ['responseContext', 'playabilityStatus', 'streamingData', 'videoDetails'];
    function isPlain(o) { return o !== null && typeof o === 'object' && !Array.isArray(o); }
    function hasMarks(o) {
      for (var i = 0; i < ytMarks.length; i++) if (Object.prototype.hasOwnProperty.call(o, ytMarks[i])) return true;
      return false;
    }
    function stripAds(o) {
      if (!isPlain(o) || !hasMarks(o)) return;
      for (var i = 0; i < adKeys.length; i++) delete o[adKeys[i]];
      if (isPlain(o.playerResponse)) stripAds(o.playerResponse);
    }
    function prune(v) {
      try {
        if (Array.isArray(v)) { for (var i = 0; i < v.length && i < 8; i++) stripAds(v[i]); }
        else stripAds(v);
      } catch(e) {}
      return v;
    }
    try {
      var origParse = JSON.parse;
      JSON.parse = function() { return prune(origParse.apply(JSON, arguments)); };
    } catch(e) {}
    try {
      var origJson = Response.prototype.json;
      Response.prototype.json = function() { return origJson.apply(this, arguments).then(prune); };
    } catch(e) {}

    // Fallback skipper if an ad plays anyway: mute and 16x speed during ad-showing
    var savedState = null;
    setInterval(function(){
      if (window.__siftShieldDisabled) return;
      var player = document.getElementById('movie_player');
      var video = document.querySelector('video.html5-main-video');
      if (!player || !video) return;
      var adShowing = player.classList.contains('ad-showing');
      if (adShowing) {
        if (!savedState) savedState = { muted: video.muted, rate: video.playbackRate };
        video.muted = true;
        if (video.playbackRate < 8) video.playbackRate = 16;
        var skipBtn = document.querySelector('.ytp-skip-ad-button, .ytp-ad-skip-button, .ytp-ad-skip-button-modern');
        if (skipBtn) skipBtn.click();
      } else if (savedState) {
        video.muted = savedState.muted;
        video.playbackRate = savedState.rate || 1;
        savedState = null;
      }
    }, 250);
  }
})();";
        }

        internal static string ToJsString(string value)
        {
            return JsonStore.CreateSerializer().Serialize(value ?? "");
        }
    }
}
