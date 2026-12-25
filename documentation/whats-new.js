(function () {
  'use strict';

  var API = 'https://api.kovano.lat';
  var STATUS = document.getElementById('changelog-status');
  var LIST = document.getElementById('changelog');

  function escapeHtml(text) {
    return String(text || '')
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;');
  }

  function formatInline(text) {
    return text
      .replace(/`([^`]+)`/g, '<code>$1</code>')
      .replace(/\*\*([^*]+)\*\*/g, '<strong>$1</strong>')
      .replace(/\[([^\]]+)\]\((https?:\/\/[^)\s]+)\)/g, '<a href="$2">$1</a>');
  }

  function renderMarkdown(body) {
    var lines = String(body || '').replace(/\r/g, '').split('\n');
    var html = '';
    var inList = false;

    function closeList() {
      if (inList) {
        html += '</ul>';
        inList = false;
      }
    }

    lines.forEach(function (line) {
      var trimmed = line.trim();

      if (!trimmed) {
        closeList();
        return;
      }

      if (/^#\s+/.test(trimmed)) return;

      if (/^###\s+/.test(trimmed)) {
        closeList();
        html += '<h4>' + formatInline(escapeHtml(trimmed.replace(/^###\s+/, ''))) + '</h4>';
        return;
      }

      if (/^##\s+/.test(trimmed)) {
        closeList();
        html += '<h3>' + formatInline(escapeHtml(trimmed.replace(/^##\s+/, ''))) + '</h3>';
        return;
      }

      if (/^[-*]\s+/.test(trimmed)) {
        if (!inList) {
          html += '<ul>';
          inList = true;
        }
        html += '<li>' + formatInline(escapeHtml(trimmed.replace(/^[-*]\s+/, ''))) + '</li>';
        return;
      }

      closeList();
      html += '<p>' + formatInline(escapeHtml(trimmed)) + '</p>';
    });

    closeList();
    return html;
  }

  function formatDate(value) {
    if (!value) return '';
    var date = new Date(value);
    if (isNaN(date.getTime())) return value;
    return date.toLocaleDateString('en-US', { year: 'numeric', month: 'long', day: 'numeric' });
  }

  function render(releases) {
    if (!releases || !releases.length) {
      STATUS.textContent = 'No releases are published yet.';
      return;
    }

    STATUS.textContent = 'Showing ' + releases.length + (releases.length === 1 ? ' release.' : ' releases.');

    LIST.innerHTML = releases.map(function (release) {
      var badge = release.prerelease || /alpha|beta|rc/i.test(release.tag_name || '')
        ? '<span class="release-badge">Pre-release</span>'
        : '';
      var date = formatDate(release.published_at || release.created_at);
      return '<article class="release-card">' +
        '<header class="release-head">' +
          '<h2>' + escapeHtml(release.name || release.tag_name || release.version) + '</h2>' +
          badge +
        '</header>' +
        '<p class="release-meta">' + escapeHtml(date) + ' · <a href="' + escapeHtml(release.html_url) + '">View on GitHub</a></p>' +
        '<div class="release-body">' + renderMarkdown(release.body) + '</div>' +
      '</article>';
    }).join('');
  }

  fetch(API + '/changelog.json?t=' + Date.now(), { cache: 'no-store' })
    .then(function (res) {
      if (!res.ok) throw new Error('HTTP ' + res.status);
      return res.json();
    })
    .then(function (data) { render(data.releases || []); })
    .catch(function () {
      STATUS.innerHTML = 'Could not load the changelog right now. See <a href="https://github.com/getrovian/rovian/releases">GitHub Releases</a>.';
    });
})();
