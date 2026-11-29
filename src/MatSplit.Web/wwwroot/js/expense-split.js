/*
    MatSplit - the split of an expense (Pages/Groups/Expenses/Edit)
    ---------------------------------------------------------------------------
    A preview while the user types; the server does the exact split on save (BalanceService.Distribute). Display only:
    nothing here changes what the form posts, except the "Rest" button, which types the open remainder into a field.

      * Every member row ([data-ef-share]) shows its share: "Gleichmäßig nach Anteilen" by the persons of the group
        (data-group-factor), "Individuelle Anteile" by the persons in the row of everybody who takes part, both with the
        largest remainder in whole cents like the server. "Feste Beträge" shows the fixed amount in the field.
      * A member who does not take part is muted and says so in words.
      * "Feste Beträge": the box under the list says what is still to be distributed, all of it, or how much is too much
        (a tint of MatUi and an icon, the words say it too); "Rest" adopts the open remainder into an empty field.
      * The used categories under the category field fill it with one tap.

    Dependency free, ES5 syntax, works offline - no CDN, no bundler. The ids and names it reads are those of the page:
    #expense-form, Input.Amount, Input.ShareMode, Input.Shares[i].IsIncluded / .ShareFactor / .Amount, Input.Category.
*/
(function () {
    'use strict';

    var form = document.getElementById('expense-form');
    if (!form) {
        return;
    }

    var symbol = form.getAttribute('data-ef-currency') || '€';
    var amountInput = form.querySelector('[name="Input.Amount"]');
    var rows = Array.prototype.slice.call(form.querySelectorAll('[data-ef-share]')).map(function (row) {
        return {
            el: row,
            userId: parseInt(row.getAttribute('data-user'), 10) || 0,
            groupFactor: Math.max(1, parseInt(row.getAttribute('data-group-factor'), 10) || 1),
            include: row.querySelector('input[type="checkbox"][name$=".IsIncluded"]'),
            factor: row.querySelector('[name$=".ShareFactor"]'),
            amount: row.querySelector('[name$=".Amount"]'),
            apply: row.querySelector('[data-ef-apply]'),
            text: row.querySelector('[data-ef-share-text]'),
            note: row.querySelector('[data-ef-share-amount]')
        };
    });
    var remainingBox = form.querySelector('[data-ef-remaining]');
    var remainingText = form.querySelector('[data-ef-remaining-text]');

    /* ------------------------------ numbers ------------------------------ */

    /* "12,50", "12.50", "1.234,56" -> 1250 / 123456 cents; the separator that comes last is the decimal one. */
    function cents(raw) {
        var text = String(raw == null ? '' : raw).replace(/[\s €$£]/g, '');
        if (!text) {
            return 0;
        }
        var dot = text.lastIndexOf('.');
        var comma = text.lastIndexOf(',');
        if (dot >= 0 && comma >= 0) {
            text = comma > dot ? text.replace(/\./g, '').replace(',', '.') : text.replace(/,/g, '');
        } else if (comma >= 0) {
            text = text.replace(',', '.');
        }
        var value = parseFloat(text);
        return isNaN(value) ? 0 : Math.round(value * 100);
    }

    function number(valueCents) {
        var negative = valueCents < 0;
        var abs = Math.abs(valueCents);
        var whole = String(Math.floor(abs / 100)).replace(/\B(?=(\d{3})+(?!\d))/g, '.');
        var fraction = String(abs % 100);
        return (negative ? '-' : '') + whole + ',' + (fraction.length < 2 ? '0' + fraction : fraction);
    }

    function money(valueCents) {
        return number(valueCents) + ' ' + symbol;
    }

    /* The value of a money field: invariant, with a dot (site.js keeps it so for the model binder). */
    function invariant(valueCents) {
        return (valueCents / 100).toFixed(2);
    }

    function persons(count) {
        return count === 1 ? '1 Person' : count + ' Personen';
    }

    function factorOf(row) {
        var value = row.factor ? parseInt(row.factor.value, 10) : NaN;
        return isNaN(value) ? 1 : Math.min(100, Math.max(1, value));
    }

    /* The largest remainder in whole cents, ties by user id: the split of BalanceService.Distribute. */
    function distribute(total, parts) {
        var result = {};
        var sum = 0;
        parts.forEach(function (part) {
            sum += part.weight;
        });
        if (total <= 0 || sum <= 0) {
            return result;
        }

        var given = 0;
        var portions = parts.map(function (part) {
            var exact = total * part.weight;
            var base = Math.floor(exact / sum);
            given += base;
            return { id: part.id, base: base, rest: exact % sum };
        });

        var left = total - given;
        portions.sort(function (a, b) {
            return b.rest - a.rest || a.id - b.id;
        });
        portions.forEach(function (portion) {
            var extra = left > 0 ? 1 : 0;
            left -= extra;
            result[portion.id] = portion.base + extra;
        });
        return result;
    }

    /* ------------------------------ the rows ----------------------------- */

    function mode() {
        var checked = form.querySelector('input[name="Input.ShareMode"]:checked');
        return checked ? checked.value : 'Equal';
    }

    function included(row, current) {
        return current === 'Equal' || !row.include || row.include.checked;
    }

    function setIcon(box, name) {
        var use = box ? box.querySelector('use') : null;
        if (use) {
            use.setAttribute('href', '#mat-i-' + name);
        }
    }

    function showRemaining(state, text) {
        if (!remainingBox) {
            return;
        }
        remainingBox.classList.remove('mat-tint-info', 'mat-tint-warning', 'mat-tint-success', 'mat-tint-danger');
        remainingBox.classList.add('mat-tint-' + state);
        setIcon(remainingBox, state === 'success' ? 'check-circle' : state === 'danger' ? 'alert' : state === 'warning' ? 'clock' : 'info');
        if (remainingText && remainingText.textContent !== text) {
            remainingText.textContent = text;
        }
    }

    function recalc() {
        var current = mode();
        var total = cents(amountInput ? amountInput.value : '');
        var shares = {};

        if (current === 'Equal' || current === 'Factors') {
            shares = distribute(total, rows.filter(function (row) {
                return included(row, current);
            }).map(function (row) {
                return { id: row.userId, weight: current === 'Equal' ? row.groupFactor : factorOf(row) };
            }));
        }

        var fixedSum = 0;
        if (current === 'Amounts') {
            rows.forEach(function (row) {
                if (included(row, current) && row.amount) {
                    fixedSum += Math.max(0, cents(row.amount.value));
                }
            });
        }
        var open = total - fixedSum;

        rows.forEach(function (row) {
            var takesPart = included(row, current);
            var text;
            var note = '';

            if (!takesPart) {
                text = 'Nicht beteiligt';
            } else if (current === 'Amounts') {
                text = 'Fester Betrag';
            } else {
                text = persons(current === 'Equal' ? row.groupFactor : factorOf(row));
                if (total > 0 && shares[row.userId] !== undefined) {
                    note = money(shares[row.userId]);
                }
            }

            row.el.classList.toggle('is-out', !takesPart);
            if (row.text && row.text.textContent !== text) {
                row.text.textContent = text;
            }
            if (row.note && row.note.textContent !== note) {
                row.note.textContent = note;
            }

            // "Feste Beträge": the open remainder as the placeholder, and "Rest" for an empty field of somebody who takes part.
            // The placeholder has the invariant form of a money field (site.js keeps the dot), as "Rest" types it in.
            if (row.amount && current === 'Amounts') {
                var empty = (row.amount.value || '').trim() === '';
                var canApply = takesPart && empty && open > 0;
                row.amount.setAttribute('placeholder', canApply ? invariant(open) : '0.00');

                if (row.apply) {
                    row.apply.hidden = !canApply;
                    if (canApply) {
                        // the name starts with the visible word (WCAG 2.5.3)
                        var label = 'Rest von ' + money(open) + ' übernehmen';
                        row.apply.setAttribute('data-ef-remaining', String(open));
                        row.apply.setAttribute('aria-label', label);
                        row.apply.setAttribute('data-tip', label);
                    }
                }
            }
        });

        if (current === 'Amounts') {
            if (total <= 0) {
                showRemaining('info', 'Gib oben den Betrag ein, dann verteile ihn hier.');
            } else if (open === 0) {
                showRemaining('success', 'Alles verteilt: ' + money(total));
            } else if (open > 0) {
                showRemaining('warning', 'Noch ' + money(open) + ' zu verteilen (' + money(fixedSum) + ' von ' + money(total) + ')');
            } else {
                showRemaining('danger', money(-open) + ' zu viel verteilt (' + money(fixedSum) + ' von ' + money(total) + ')');
            }
        }
    }

    rows.forEach(function (row) {
        if (!row.apply || !row.amount) {
            return;
        }
        row.apply.addEventListener('click', function () {
            var open = parseInt(row.apply.getAttribute('data-ef-remaining') || '0', 10);
            if (!(open > 0)) {
                return;
            }
            // Invariant dot: site.js keeps money fields dot-separated for the model binder.
            row.amount.value = invariant(open);
            row.amount.dispatchEvent(new Event('input', { bubbles: true }));
            row.amount.dispatchEvent(new Event('change', { bubbles: true }));
            row.amount.focus();
        });
    });

    /* ---------------------------- categories ----------------------------- */

    var categoryInput = form.querySelector('[name="Input.Category"]');
    var picks = form.querySelector('[data-ef-categories]');

    function markCategory() {
        if (!picks || !categoryInput) {
            return;
        }
        var value = (categoryInput.value || '').trim().toLowerCase();
        Array.prototype.forEach.call(picks.querySelectorAll('[data-ef-category]'), function (button) {
            var on = (button.getAttribute('data-ef-category') || '').toLowerCase() === value && value !== '';
            button.setAttribute('aria-pressed', on ? 'true' : 'false');
        });
    }

    if (picks && categoryInput) {
        picks.hidden = false;
        picks.addEventListener('click', function (event) {
            var button = event.target.closest ? event.target.closest('[data-ef-category]') : null;
            if (!button) {
                return;
            }
            categoryInput.value = button.getAttribute('data-ef-category') || '';
            categoryInput.dispatchEvent(new Event('input', { bubbles: true }));
            categoryInput.dispatchEvent(new Event('change', { bubbles: true }));
        });
        markCategory();
    }

    /* -------------------------------- boot ------------------------------- */

    form.addEventListener('input', function () {
        recalc();
        markCategory();
    });
    form.addEventListener('change', function () {
        recalc();
        markCategory();
    });

    // A reset (offline-sync.js after an entry was queued) puts the fields back without a change event: the dependent parts
    // of MatUi and the preview are brought in line once the browser has reset the values.
    form.addEventListener('reset', function () {
        setTimeout(function () {
            var checked = form.querySelector('input[name="Input.ShareMode"]:checked');
            if (checked) {
                checked.dispatchEvent(new Event('change', { bubbles: true }));
            }
            recalc();
            markCategory();
        }, 0);
    });

    recalc();
})();
