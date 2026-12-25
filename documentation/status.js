(function () {
  'use strict';

  var API = 'https://api.kovano.lat';

  function text(id, value) {
    var el = document.getElementById(id);
    if (el) el.textContent = value;
  }

  function formatBytes(bytes) {
    if (!bytes || bytes <= 0) return '-';
    if (bytes >= 1024 * 1024) return (bytes / (1024 * 1024)).toFixed(1) + ' MB';
    if (bytes >= 1024) return (bytes / 1024).toFixed(1) + ' KB';
    return bytes + ' B';
  }

  function load() {
    Promise.all([
      fetch(API + '/status.json?t=' + Date.now(), { cache: 'no-store' }).then(function (r) { if (!r.ok) throw new Error('HTTP ' + r.status); return r.json(); }),
      fetch(API + '/download-latest.json?t=' + Date.now(), { cache: 'no-store' }).then(function (r) { if (!r.ok) throw new Error('HTTP ' + r.status); return r.json(); })
    ]).then(function (results) {
      var status = results[0];
      var latest = results[1];

      var label = document.getElementById('status-label');
      var ok = status.status === 'operational';
      if (label) {
        label.textContent = ok ? 'Operational' : 'Degraded';
        label.classList.add(ok ? 'status-ok' : 'status-bad');
      }
      text('status-message', (status.message || '') + ' Last updated: ' + (status.updated_at || '-'));

      var checks = document.getElementById('status-checks');
      if (checks) {
        var checkNames = {
          github_release: 'GitHub release',
          github_repository: 'GitHub repository',
          download_file: 'Download file',
          website: 'Website'
        };
        checks.innerHTML = (status.checks || []).map(function (check) {
          var label = checkNames[check.name] || check.name;
          return '<li><span class="check-badge ' + (check.ok ? 'status-ok' : 'status-bad') + '">' +
            (check.ok ? 'OK' : 'Failed') + '</span> <strong>' + label + '</strong> - ' + (check.detail || '') + '</li>';
        }).join('');
      }

      var versionEl = document.getElementById('status-version');
      if (versionEl) {
        versionEl.innerHTML = '<p><strong>Rovian ' + (latest.version || '-') + '</strong>' +
          (latest.prerelease ? ' <span class="release-badge">Pre-release</span>' : '') + '</p>' +
          '<p class="doc-meta">File: ' + (latest.file_name || '-') + ' · Size: ' + formatBytes(latest.size) +
          ' · <a href="' + (latest.html_url || '#') + '">Release page</a></p>' +
          '<p class="doc-meta">SHA-256: <code>' + (latest.digest || '-') + '</code></p>';
      }

      var downloads = document.getElementById('status-downloads');
      if (downloads) {
        var channels = latest.channels || {};
        var items = [];
        if (latest.download_url) items.push('<li><a href="' + latest.download_url + '">Latest build (Rovian ' + latest.version + ')</a></li>');
        if (channels.stable && channels.stable.download_url) items.push('<li><a href="' + channels.stable.download_url + '">Stable build (Rovian ' + channels.stable.version + ')</a></li>');
        if (channels.alpha && channels.alpha.download_url) items.push('<li><a href="' + channels.alpha.download_url + '">Alpha build (Rovian ' + channels.alpha.version + ')</a></li>');
        items.push('<li><a href="https://github.com/getrovian/rovian/releases">GitHub Releases</a></li>');
        downloads.innerHTML = items.join('');
      }
    }).catch(function () {
      var label = document.getElementById('status-label');
      if (label) {
        label.textContent = 'Unavailable';
        label.classList.add('status-bad');
      }
      text('status-message', 'Could not reach the Rovian API right now.');
    });
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', load);
  } else {
    load();
  }
})();
