(function () {
  // Automatically resolve GitHub repo URL & direct dist/TrayBatt.exe download when hosted on github.io
  var host = window.location.hostname;
  if (host.endsWith(".github.io")) {
    var user = host.replace(".github.io", "");
    var parts = window.location.pathname.split("/").filter(Boolean);
    var repo = parts.length > 0 ? parts[0] : "";
    if (user && repo) {
      var repoUrl = "https://github.com/" + user + "/" + repo;
      var exeUrl = repoUrl + "/raw/main/dist/TrayBatt.exe";

      document.querySelectorAll(".js-download-link").forEach(function (el) {
        el.setAttribute("href", exeUrl);
      });
      document.querySelectorAll(".js-repo-link").forEach(function (el) {
        el.setAttribute("href", repoUrl);
        el.setAttribute("target", "_blank");
        el.setAttribute("rel", "noopener noreferrer");
      });
      document.querySelectorAll(".js-issues-link").forEach(function (el) {
        el.setAttribute("href", repoUrl + "/issues");
        el.setAttribute("target", "_blank");
        el.setAttribute("rel", "noopener noreferrer");
      });
      document.querySelectorAll(".js-license-link").forEach(function (el) {
        el.setAttribute("href", repoUrl + "/blob/main/LICENSE");
        el.setAttribute("target", "_blank");
        el.setAttribute("rel", "noopener noreferrer");
      });
    }
  }

  // Interactive taskbar percentage preview
  function applyColorClass(el, pct) {
    el.classList.remove("pct-green", "pct-orange", "pct-red");
    if (pct >= 50) {
      el.classList.add("pct-green");
    } else if (pct < 20) {
      el.classList.add("pct-red");
    } else {
      el.classList.add("pct-orange");
    }
  }

  function bindSlider(sliderId, labelId, pctId) {
    var slider = document.getElementById(sliderId);
    var label = document.getElementById(labelId);
    var pctEl = document.getElementById(pctId);
    if (!slider || !label || !pctEl) return;

    slider.addEventListener("input", function () {
      var val = parseInt(slider.value, 10);
      label.textContent = val + "%";
      pctEl.textContent = val + "%";
      applyColorClass(pctEl, val);
    });
  }

  bindSlider("mouse-slider", "mouse-slider-val", "preview-mouse-pct");
  bindSlider("headset-slider", "headset-slider-val", "preview-headset-pct");
})();
