/* ==========================================================================
   MatSplit - the offline page (offline.html, shown by the service worker when a page cannot be loaded).
   Says whether the device or the server is offline, how many entries wait in the outbox of
   offline-sync.js, and reloads as soon as the connection is back ("Erneut versuchen" checks /health).
   ========================================================================== */
(function () {
    'use strict';

    var status = document.getElementById('off-status');
    var queue = document.getElementById('off-queue');
    var queueText = document.getElementById('off-queue-text');
    var retry = document.getElementById('off-retry');

    function showStatus(text) {
        if (status) {
            status.textContent = text;
        }
    }

    function renderQueue() {
        if (!queue || !window.MatSplitOffline) {
            return;
        }

        window.MatSplitOffline.list().then(function (items) {
            if (!items || items.length === 0) {
                queue.hidden = true;
                return;
            }

            var failed = items.filter(function (item) { return item.status === 'error'; }).length;
            var text = items.length === 1
                ? '1 Eintrag wartet auf die Synchronisierung.'
                : items.length + ' Einträge warten auf die Synchronisierung.';

            if (failed > 0) {
                text += ' ' + failed + ' davon wurde(n) vom Server abgelehnt.';
            }

            queueText.textContent = text;
            queue.hidden = false;
        }).catch(function () {
            queue.hidden = true;
        });
    }

    function attempt() {
        showStatus('Verbindung wird geprüft …');
        window.fetch('/health', { cache: 'no-store', credentials: 'same-origin' })
            .then(function (response) {
                if (!response.ok) {
                    throw new Error('offline');
                }
                showStatus('Verbindung steht – Seite wird neu geladen …');
                window.location.reload();
            })
            .catch(function () {
                showStatus('Noch keine Verbindung. Versuche es später erneut.');
            });
    }

    if (retry) {
        retry.addEventListener('click', attempt);
    }

    window.addEventListener('online', function () {
        showStatus('Verbindung erkannt – Seite wird neu geladen …');
        window.setTimeout(function () { window.location.reload(); }, 600);
    });

    window.addEventListener('offline', function () {
        showStatus('Das Gerät ist offline.');
    });

    window.setTimeout(renderQueue, 400);
    showStatus(navigator.onLine === false
        ? 'Das Gerät ist offline.'
        : 'Das Gerät ist online, der Server antwortet aber nicht.');
})();
