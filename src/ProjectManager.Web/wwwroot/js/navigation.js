'use strict';
(() => {
  const badge = document.querySelector('[data-notification-count]');
  if (!badge) return;
  fetch('/Notifications/Count', { credentials: 'same-origin', headers: { Accept: 'application/json' } })
    .then(response => response.ok ? response.json() : null)
    .then(data => {
      if (!Number.isInteger(data?.unread) || data.unread < 1) return;
      badge.textContent = String(data.unread);
      badge.setAttribute('aria-label', data.unread + ' непрочитаних');
      badge.hidden = false;
    })
    .catch(() => { /* The notification page remains available. */ });
})();
