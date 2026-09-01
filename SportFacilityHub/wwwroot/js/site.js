// ---- Toast auto-dismiss ---------------------------------------------------
// Mirrors widgets.py's Toast/ToastManager: small notices that fade
// themselves out after a delay instead of sitting as permanent banners.
// Hand-written (no Bootstrap JS) - Bootstrap's CSS still styles the .toast
// classes visually, this just handles the auto-dismiss timer and the close
// button click, which used to be bootstrap.Toast's job.
document.addEventListener('DOMContentLoaded', function () {
    document.querySelectorAll('.toast').forEach(function (el) {
        new bootstrap.Toast(el).show();
    });
});

// ---- Live password requirement checklist ----------------------------------
// Shows 3 lines under a password field (8+ chars, 1 uppercase, 1 special
// character) that flip between ✅/❌ as the person types, instead of only
// finding out they didn't meet the rule after submitting.
// ---- Password show/hide toggle ---------------------------------------------
// Wraps every <input type="password"> on the page with an 👁️ button that
// toggles it to plain text and back - applied automatically on load so no
// per-page wiring is needed, matching every password field in the app
// (login, register, reset, change password, etc.).
function initPasswordToggles() {
    document.querySelectorAll('input[type="password"]').forEach(function (input) {
        if (input.closest('.password-toggle-wrap')) return; // already wrapped

        const wrap = document.createElement('div');
        wrap.className = 'password-toggle-wrap';
        input.parentNode.insertBefore(wrap, input);
        wrap.appendChild(input);

        const btn = document.createElement('button');
        btn.type = 'button';
        btn.className = 'password-toggle-btn';
        btn.setAttribute('aria-label', 'Show password');
        btn.textContent = '👁️';
        wrap.appendChild(btn);

        btn.addEventListener('click', function () {
            const showing = input.type === 'text';
            input.type = showing ? 'password' : 'text';
            btn.textContent = showing ? '👁️' : '🙈';
            btn.setAttribute('aria-label', showing ? 'Show password' : 'Hide password');
        });
    });
}
document.addEventListener('DOMContentLoaded', initPasswordToggles);

function attachPasswordChecklist(inputId, checklistId) {
    const input = document.getElementById(inputId);
    const checklist = document.getElementById(checklistId);
    if (!input || !checklist) return;

    const rules = {
        length: v => v.length >= 8,
        upper: v => /[A-Z]/.test(v),
        special: v => /[^a-zA-Z0-9]/.test(v)
    };

    function update() {
        const v = input.value || '';
        checklist.querySelectorAll('[data-rule]').forEach(function (el) {
            const ok = rules[el.dataset.rule](v);
            el.classList.toggle('rule-ok', ok);
            el.classList.toggle('rule-bad', !ok);
            const icon = el.querySelector('.rule-icon');
            if (icon) icon.textContent = ok ? '✅' : '❌';
        });
    }

    input.addEventListener('input', update);
    update();
}

// ---- Light/dark theme toggle -------------------------------------------
// No full page rebuild needed: swapping the `data-theme` attribute flips
// every CSS variable in site.css instantly. Preference is remembered in a
// cookie so it survives across pages and future visits.
(function () {
    function getCookie(name) {
        const match = document.cookie.match(new RegExp('(^| )' + name + '=([^;]+)'));
        return match ? match[2] : null;
    }
    function setCookie(name, value, days) {
        const expires = new Date(Date.now() + days * 864e5).toUTCString();
        document.cookie = `${name}=${value}; expires=${expires}; path=/`;
    }

    const root = document.documentElement;
    const btn = document.getElementById('themeToggleBtn');
    const saved = getCookie('theme') || 'light';
    root.setAttribute('data-theme', saved);
    if (btn) btn.textContent = saved === 'dark' ? '☀️' : '🌙';

    if (btn) {
        btn.addEventListener('click', function () {
            const next = root.getAttribute('data-theme') === 'dark' ? 'light' : 'dark';
            root.setAttribute('data-theme', next);
            setCookie('theme', next, 365);
            btn.textContent = next === 'dark' ? '☀️' : '🌙';
        });
    }
})();

// ---- Webcam ID card scanner (Users > Add User) ----------------------------
// Direct web equivalent of id_scanner.py's CameraScanDialog: live preview ->
// Capture -> POST the frame to /Scan/IdCard -> whatever fields come back
// fill in immediately (still fully editable), exactly like the desktop
// dialog applies fields as soon as recognition finishes rather than
// waiting for an extra "use this scan" click.
function initIdCardScanner(opts) {
    const video = document.getElementById(opts.videoId);
    const canvas = document.getElementById(opts.canvasId);
    const startBtn = document.getElementById(opts.startBtnId);
    const captureBtn = document.getElementById(opts.captureBtnId);
    const againBtn = document.getElementById(opts.againBtnId);
    const status = document.getElementById(opts.statusId);
    if (!video || !canvas || !startBtn || !captureBtn) return;

    let stream = null;

    function ddmmyyyyToInputDate(value) {
        // "23-12-2027" -> "2027-12-23" for an <input type="date">
        const m = /^(\d{2})-(\d{2})-(\d{4})$/.exec(value);
        return m ? `${m[3]}-${m[2]}-${m[1]}` : '';
    }

    startBtn.addEventListener('click', async function () {
        try {
            stream = await navigator.mediaDevices.getUserMedia({ video: true });
            video.srcObject = stream;
            video.style.display = 'block';
            captureBtn.disabled = false;
            startBtn.style.display = 'none';
        } catch (err) {
            status.textContent = 'Could not access the webcam: ' + err.message;
        }
    });

    captureBtn.addEventListener('click', function () {
        canvas.width = video.videoWidth;
        canvas.height = video.videoHeight;
        canvas.getContext('2d').drawImage(video, 0, 0);
        canvas.style.display = 'block';
        video.style.display = 'none';
        captureBtn.disabled = true;
        againBtn.style.display = 'inline-block';
        status.textContent = 'Reading card...';

        canvas.toBlob(async function (blob) {
            const formData = new FormData();
            formData.append('frame', blob, 'capture.jpg');
            const tokenInput = document.querySelector('input[name="__RequestVerificationToken"]');
            if (tokenInput) formData.append('__RequestVerificationToken', tokenInput.value);

            try {
                const resp = await fetch(opts.scanUrl, { method: 'POST', body: formData });
                const result = await resp.json();

                for (const key of ['name', 'barcodeNumber']) {
                    const selector = opts.fieldMap[key];
                    if (selector && result[key]) {
                        const el = document.querySelector(selector);
                        if (el && !el.value) el.value = result[key];
                    }
                }
                if (opts.fieldMap.expiryDate && result.expiryDate) {
                    const el = document.querySelector(opts.fieldMap.expiryDate);
                    const converted = ddmmyyyyToInputDate(result.expiryDate);
                    if (el && converted && !el.value) el.value = converted;
                }

                status.textContent = result.message || 'Done.';
            } catch (err) {
                status.textContent = 'Scan failed: ' + err.message;
            }
        }, 'image/jpeg', 0.9);

        if (stream) stream.getTracks().forEach(t => t.stop());
    });

    if (againBtn) {
        againBtn.addEventListener('click', async function () {
            canvas.style.display = 'none';
            status.textContent = '';
            againBtn.style.display = 'none';
            try {
                stream = await navigator.mediaDevices.getUserMedia({ video: true });
                video.srcObject = stream;
                video.style.display = 'block';
                captureBtn.disabled = false;
            } catch (err) {
                status.textContent = 'Could not access the webcam: ' + err.message;
            }
        });
    }
}

// ---- Webcam profile-photo capture (Member > Profile) --------------------
// Additional feature: lets a member snap a profile picture with their
// webcam instead of only uploading a file, mirroring the desktop app's
// camera-based capture flow (id_scanner.py's CameraScanDialog).
function initWebcamCapture(videoId, canvasId, startBtnId, captureBtnId, fileInputId) {
    const video = document.getElementById(videoId);
    const canvas = document.getElementById(canvasId);
    const startBtn = document.getElementById(startBtnId);
    const captureBtn = document.getElementById(captureBtnId);
    const fileInput = document.getElementById(fileInputId);
    let stream = null;

    if (!video || !canvas || !startBtn || !captureBtn) return;

    startBtn.addEventListener('click', async function () {
        try {
            stream = await navigator.mediaDevices.getUserMedia({ video: true });
            video.srcObject = stream;
            video.style.display = 'block';
            captureBtn.disabled = false;
        } catch (err) {
            alert('Could not access the webcam: ' + err.message);
        }
    });

    captureBtn.addEventListener('click', function () {
        canvas.width = video.videoWidth;
        canvas.height = video.videoHeight;
        canvas.getContext('2d').drawImage(video, 0, 0);
        canvas.toBlob(function (blob) {
            const file = new File([blob], 'webcam-capture.jpg', { type: 'image/jpeg' });
            const dt = new DataTransfer();
            dt.items.add(file);
            fileInput.files = dt.files;
            document.getElementById('profilePhotoForm').submit();
        }, 'image/jpeg', 0.9);

        if (stream) stream.getTracks().forEach(t => t.stop());
    });
}

// ---- Sortable table columns (click a header to sort A-Z/Z-A or 1-100/100-1) -----
// Applied automatically to every .table on the page - no per-page wiring
// needed. Skips any column whose header has no text (action-button
// columns) since there's nothing meaningful to sort there. Numeric-looking
// columns sort numerically; everything else sorts as text.
function makeSortable(table) {
    const headerRow = table.querySelector('thead tr');
    const tbody = table.querySelector('tbody');
    if (!headerRow || !tbody) return;

    Array.from(headerRow.children).forEach(function (th, colIndex) {
        const label = th.textContent.trim();
        if (!label) return; // empty header (e.g. an actions column) - not sortable

        th.classList.add('sortable-col');
        const arrow = document.createElement('span');
        arrow.className = 'sort-arrow';
        arrow.textContent = '';
        th.appendChild(arrow);

        let currentDir = null; // null | 'asc' | 'desc'

        th.addEventListener('click', function () {
            // Reset every other header's arrow/state before applying this one.
            Array.from(headerRow.children).forEach(function (otherTh) {
                if (otherTh === th) return;
                const otherArrow = otherTh.querySelector('.sort-arrow');
                if (otherArrow) otherArrow.textContent = '';
                otherTh.dataset.sortDir = '';
            });

            currentDir = currentDir === 'asc' ? 'desc' : 'asc';
            arrow.textContent = currentDir === 'asc' ? ' ↥' : ' ↧';

            const rows = Array.from(tbody.querySelectorAll('tr'));
            const cellText = (row) => (row.children[colIndex] ? row.children[colIndex].textContent.trim() : '');

            const allNumeric = rows.every(function (row) {
                const t = cellText(row).replace(/[^0-9.\-]/g, '');
                return t !== '' && !isNaN(parseFloat(t));
            });

            rows.sort(function (a, b) {
                let va = cellText(a), vb = cellText(b);
                if (allNumeric) {
                    va = parseFloat(va.replace(/[^0-9.\-]/g, ''));
                    vb = parseFloat(vb.replace(/[^0-9.\-]/g, ''));
                    return currentDir === 'asc' ? va - vb : vb - va;
                }
                return currentDir === 'asc' ? va.localeCompare(vb) : vb.localeCompare(va);
            });

            rows.forEach(function (row) { tbody.appendChild(row); });
        });
    });
}
document.addEventListener('DOMContentLoaded', function () {
    document.querySelectorAll('table.table').forEach(makeSortable);
});

// ---- Feedback modal: live word count + photo count limit -----------------
document.addEventListener('DOMContentLoaded', function () {
    const message = document.getElementById('feedbackMessage');
    const wordCountEl = document.getElementById('feedbackWordCount');
    const images = document.getElementById('feedbackImages');
    const imageCountEl = document.getElementById('feedbackImageCount');
    const submitBtn = document.getElementById('feedbackSubmitBtn');
    if (!message) return; // feedback modal isn't on this page render (shouldn't happen - it's in the footer - but guard anyway)

    const MAX_WORDS = 500;
    const MAX_IMAGES = 5;

    message.addEventListener('input', function () {
        const words = message.value.trim().split(/\s+/).filter(Boolean);
        wordCountEl.textContent = words.length;
        const overLimit = words.length > MAX_WORDS;
        wordCountEl.style.color = overLimit ? 'var(--danger)' : '';
        submitBtn.disabled = overLimit;
    });

    images.addEventListener('change', function () {
        if (images.files.length > MAX_IMAGES) {
            imageCountEl.textContent = `Please select at most ${MAX_IMAGES} photos - you picked ${images.files.length}.`;
            imageCountEl.style.color = 'var(--danger)';
            images.value = ''; // clear the selection so a stale over-limit selection can't be submitted
        } else if (images.files.length > 0) {
            imageCountEl.textContent = `${images.files.length} photo(s) selected.`;
            imageCountEl.style.color = '';
        } else {
            imageCountEl.textContent = '';
        }
    });
});
