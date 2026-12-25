(function () {
  'use strict';

  var API = 'https://api.kovano.lat';

  function formatBytes(bytes) {
    if (!bytes || bytes <= 0) return '-';
    if (bytes >= 1024 * 1024) return (bytes / (1024 * 1024)).toFixed(1) + ' MB';
    if (bytes >= 1024) return (bytes / 1024).toFixed(1) + ' KB';
    return bytes + ' B';
  }

  function setText(id, value) {
    var el = document.getElementById(id);
    if (el) el.textContent = value || '-';
  }

  function apply(data) {
    if (!data || !data.download_url) return;

    document.querySelectorAll('[data-download-link]').forEach(function (a) {
      a.href = data.download_url;
      a.setAttribute('download', data.file_name || '');
    });

    var channels = data.channels || {};
    document.querySelectorAll('[data-channel-link]').forEach(function (a) {
      var name = a.getAttribute('data-channel-link');
      var channel = channels[name];
      if (channel && channel.download_url) {
        a.href = channel.download_url;
        a.textContent = (name === 'stable' ? 'Download stable' : 'Download alpha') + ' ' + (channel.version || '');
      }
    });

    setText('download-version', data.version + (data.prerelease ? ' (alpha)' : ''));
    setText('download-file', data.file_name);
    setText('download-size', formatBytes(data.size));
    setText('download-sha', data.digest || '-');
    setText('download-status', 'Latest build: Rovian ' + (data.version || '') + '.');
  }

  function load() {
    fetch(API + '/download-latest.json?t=' + Date.now(), { cache: 'no-store' })
      .then(function (res) {
        if (!res.ok) throw new Error('HTTP ' + res.status);
        return res.json();
      })
      .then(apply)
      .catch(function () {
        setText('download-status', 'The API is not available right now. The Download button opens the latest GitHub release.');
      });
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', load);
  } else {
    load();
  }
})();
