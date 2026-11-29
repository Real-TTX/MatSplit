/* ==========================================================================
   MatSplit - the account page (Account/Profile).
   The preview of the PayPal link under the PayPal field follows what is typed: a paypal.me name or
   address becomes https://paypal.me/<name>; an e-mail address cannot be shown as such a link. The
   server builds the same link (PayPalLinkBuilder.ExtractHandle) and checks the value again.
   ========================================================================== */
(function () {
    'use strict';

    var PATTERN = /^[A-Za-z0-9._-]{1,64}$/;

    function extractHandle(raw) {
        var value = (raw || '').trim();
        if (!value || value.indexOf('@') >= 0) {
            return null;
        }

        var lower = value.toLowerCase();
        var marker = lower.indexOf('paypal.me/');
        if (marker >= 0) {
            value = value.substring(marker + 10);
        } else {
            marker = lower.indexOf('paypal.com/paypalme/');
            if (marker >= 0) {
                value = value.substring(marker + 20);
            }
        }

        var cut = value.search(/[?#]/);
        if (cut >= 0) {
            value = value.substring(0, cut);
        }

        value = value.replace(/^\/+/, '').replace(/\/+$/, '').trim();

        var slash = value.indexOf('/');
        if (slash >= 0) {
            value = value.substring(0, slash);
        }

        return PATTERN.test(value) ? value : null;
    }

    function initPayPalPreview() {
        var input = document.getElementById('pf-paypal');
        var preview = document.getElementById('pf-paypal-preview');
        if (!input || !preview) {
            return;
        }

        function show(text) {
            if ('value' in preview && preview.tagName === 'INPUT') {
                preview.value = text;
            } else {
                preview.textContent = text;
            }
        }

        function update() {
            var handle = extractHandle(input.value);
            if (handle) {
                show('https://paypal.me/' + handle);
                return;
            }

            if ((input.value || '').indexOf('@') >= 0) {
                show('E-Mail-Adressen lassen sich nicht als paypal.me-Link darstellen.');
                return;
            }

            show('–');
        }

        input.addEventListener('input', update);
        input.addEventListener('change', update);
        update();
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', initPayPalPreview);
    } else {
        initPayPalPreview();
    }
})();
