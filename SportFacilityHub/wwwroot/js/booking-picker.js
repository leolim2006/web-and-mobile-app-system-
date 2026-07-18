// ============================================================================
// Booking calendar + click-to-book time slot picker.
//
// Direct port of widgets.py's BigCalendar + TimeSlotTimeline +
// DateTimeRangePicker: pick a date on a month calendar, then click a time
// slot to start a range and click again to finish it (everything in between
// must be free too) - the "click click, done" alternative to typing start/
// end times by hand that the desktop app used everywhere a booking needed a
// date/time.
// ============================================================================

function createDateTimeRangePicker(container, opts) {
    // opts: {
    //   getFacilityId: () => number,
    //   availabilityUrl: string,           // GET ?facilityId=&date=YYYY-MM-DD(&ignoreBookingId=)
    //   ignoreBookingId: number|null,
    //   startHour: 7, endHour: 22, slotMinutes: 30,
    //   initialDate: 'YYYY-MM-DD'|null, initialStart: 'HH:MM'|null, initialEnd: 'HH:MM'|null (end EXCLUSIVE, i.e. last slot's start),
    //   onChange: (dateIso, start, endExclusiveEnd) => void
    // }
    const startHour = opts.startHour ?? 7;
    const endHour = opts.endHour ?? 22;
    const slotMinutes = opts.slotMinutes ?? 30;

    const state = {
        viewYear: null, viewMonth: null, // 1-12
        selectedDate: null,              // Date object, local midnight
        booked: new Set(),               // 'HH:MM' slot-start strings, taken by another booking
        past: new Set(),                 // 'HH:MM' slot-start strings that are already in the past
        rangeStart: null, rangeEnd: null // 'HH:MM' slot-start strings; rangeEnd is the LAST slot in the range (inclusive)
    };

    // ---- DOM scaffold ------------------------------------------------------
    container.innerHTML = `
        <div class="dtrp">
            <div class="dtrp-col dtrp-cal-col">
                <div class="dtrp-step-label">1. Pick a date</div>
                <div class="bcal">
                    <div class="bcal-header">
                        <button type="button" class="bcal-nav" data-dir="-1">&lsaquo;</button>
                        <div class="bcal-title"></div>
                        <button type="button" class="bcal-nav" data-dir="1">&rsaquo;</button>
                    </div>
                    <div class="bcal-weekdays">
                        ${['Mon','Tue','Wed','Thu','Fri','Sat','Sun'].map(d => `<div>${d}</div>`).join('')}
                    </div>
                    <div class="bcal-grid"></div>
                </div>
            </div>
            <div class="dtrp-col dtrp-time-col">
                <div class="dtrp-step-label">2. Pick a time &mdash; click a slot, then click again to set the end</div>
                <div class="dtrp-legend">
                    <span><i class="dtrp-swatch available"></i>Available</span>
                    <span><i class="dtrp-swatch selected"></i>Selected</span>
                    <span><i class="dtrp-swatch booked"></i>Booked</span>
                    <span><i class="dtrp-swatch past"></i>Past</span>
                </div>
                <div class="tstimeline"></div>
            </div>
        </div>
        <div class="dtrp-selection-label">Select a date and time above to continue.</div>
    `;

    const calTitle = container.querySelector('.bcal-title');
    const calGrid = container.querySelector('.bcal-grid');
    const timeline = container.querySelector('.tstimeline');
    const selectionLbl = container.querySelector('.dtrp-selection-label');

    // ---- helpers -------------------------------------------------------------
    function toMinutes(hhmm) { const [h, m] = hhmm.split(':').map(Number); return h * 60 + m; }
    function fromMinutes(total) {
        const h = Math.floor(total / 60), m = total % 60;
        return `${String(h).padStart(2, '0')}:${String(m).padStart(2, '0')}`;
    }
    function addMinutes(hhmm, delta) { return fromMinutes(toMinutes(hhmm) + delta); }
    function isoDate(d) {
        return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
    }
    function sameDay(a, b) { return a.getFullYear() === b.getFullYear() && a.getMonth() === b.getMonth() && a.getDate() === b.getDate(); }

    // ---- BigCalendar ---------------------------------------------------------
    function renderCalendar() {
        const monthNames = ['January','February','March','April','May','June','July','August','September','October','November','December'];
        calTitle.textContent = `${monthNames[state.viewMonth - 1]} ${state.viewYear}`;

        const firstOfMonth = new Date(state.viewYear, state.viewMonth - 1, 1);
        // Monday-first offset (0 = Monday ... 6 = Sunday)
        const leadingBlanks = (firstOfMonth.getDay() + 6) % 7;
        const daysInMonth = new Date(state.viewYear, state.viewMonth, 0).getDate();
        const today = new Date(); today.setHours(0, 0, 0, 0);

        let html = '';
        for (let i = 0; i < leadingBlanks; i++) html += `<div class="bcal-day empty"></div>`;
        for (let day = 1; day <= daysInMonth; day++) {
            const thisDate = new Date(state.viewYear, state.viewMonth - 1, day);
            const isPast = thisDate < today;
            const isSelected = state.selectedDate && sameDay(thisDate, state.selectedDate);
            const isToday = sameDay(thisDate, today);
            let cls = 'bcal-day';
            if (isPast) cls += ' past';
            if (isSelected) cls += ' selected';
            else if (isToday) cls += ' today';
            html += `<div class="${cls}" data-date="${isoDate(thisDate)}">${day}</div>`;
        }
        calGrid.innerHTML = html;

        calGrid.querySelectorAll('.bcal-day:not(.empty):not(.past)').forEach(el => {
            el.addEventListener('click', function () {
                const [y, m, d] = this.dataset.date.split('-').map(Number);
                pickDate(new Date(y, m - 1, d));
            });
        });
    }

    function pickDate(d) {
        state.selectedDate = d;
        state.viewYear = d.getFullYear();
        state.viewMonth = d.getMonth() + 1;
        renderCalendar();
        refreshBooked();
    }

    container.querySelectorAll('.bcal-nav').forEach(btn => {
        btn.addEventListener('click', function () {
            const dir = parseInt(this.dataset.dir, 10);
            state.viewMonth += dir;
            if (state.viewMonth === 0) { state.viewMonth = 12; state.viewYear--; }
            if (state.viewMonth === 13) { state.viewMonth = 1; state.viewYear++; }
            renderCalendar();
        });
    });

    // ---- TimeSlotTimeline ------------------------------------------------------
    const slots = [];
    for (let t = startHour * 60; t < endHour * 60; t += slotMinutes) slots.push(fromMinutes(t));

    function buildTimeline() {
        timeline.innerHTML = slots.map(s =>
            `<div class="tstimeline-slot" data-slot="${s}">${s} &ndash; ${addMinutes(s, slotMinutes)}</div>`
        ).join('');

        timeline.querySelectorAll('.tstimeline-slot').forEach(el => {
            el.addEventListener('click', () => onSlotClick(el.dataset.slot));
            el.addEventListener('mouseenter', () => onSlotHover(el.dataset.slot));
        });
    }

    function isUnavailable(slot) { return state.booked.has(slot) || state.past.has(slot); }

    function spanSet(lo, hi) {
        const out = new Set();
        for (let t = toMinutes(lo); t <= toMinutes(hi); t += slotMinutes) out.add(fromMinutes(t));
        return out;
    }
    function spanIsFree(lo, hi) {
        for (let t = toMinutes(lo); t <= toMinutes(hi); t += slotMinutes) {
            if (isUnavailable(fromMinutes(t))) return false;
        }
        return true;
    }

    // Recomputes which slots count as "already passed" for real-time
    // behaviour - a slot starting at or before right now can't be booked.
    // Only relevant when the selected date is today; other days are
    // unaffected. Doesn't touch state.booked, so it can be safely re-run on
    // a timer without re-fetching from the server.
    function recomputePast() {
        state.past = new Set();
        if (!state.selectedDate) return;
        const now = new Date();
        if (!sameDay(state.selectedDate, now)) return;
        const nowMinutes = now.getHours() * 60 + now.getMinutes();
        for (const s of slots) {
            if (toMinutes(s) <= nowMinutes) state.past.add(s);
        }
    }

    function onSlotClick(slot) {
        if (isUnavailable(slot)) return;
        if (state.rangeStart === null || (state.rangeStart && state.rangeEnd)) {
            state.rangeStart = slot;
            state.rangeEnd = null;
        } else {
            const [lo, hi] = [state.rangeStart, slot].sort((a, b) => toMinutes(a) - toMinutes(b));
            if (spanIsFree(lo, hi)) {
                state.rangeStart = lo;
                state.rangeEnd = hi;
                notify();
            } else {
                state.rangeStart = slot;
                state.rangeEnd = null;
            }
        }
        repaintTimeline();
    }

    function onSlotHover(slot) {
        if (state.rangeStart && !state.rangeEnd) repaintTimeline(slot);
    }

    function repaintTimeline(previewSlot) {
        let previewRange = new Set();
        if (previewSlot && state.rangeStart && !state.rangeEnd) {
            const [lo, hi] = [state.rangeStart, previewSlot].sort((a, b) => toMinutes(a) - toMinutes(b));
            if (spanIsFree(lo, hi)) previewRange = spanSet(lo, hi);
        }
        const pickedRange = (state.rangeStart && state.rangeEnd) ? spanSet(state.rangeStart, state.rangeEnd) : new Set();

        timeline.querySelectorAll('.tstimeline-slot').forEach(el => {
            const slot = el.dataset.slot;
            el.classList.remove('booked', 'past', 'selected', 'preview');
            if (state.past.has(slot)) el.classList.add('past');
            else if (state.booked.has(slot)) el.classList.add('booked');
            else if (pickedRange.has(slot) || slot === state.rangeStart) el.classList.add('selected');
            else if (previewRange.has(slot)) el.classList.add('preview');
        });
    }

    function getRange() {
        if (state.rangeStart && state.rangeEnd) return [state.rangeStart, addMinutes(state.rangeEnd, slotMinutes)];
        return [null, null];
    }

    function setRange(start, end) {
        if (!start || !end) return;
        state.rangeStart = start;
        state.rangeEnd = addMinutes(end, -slotMinutes);
        repaintTimeline();
    }

    // ---- glue: fetch booked ranges for facility+date, same as booked_provider ----
    async function refreshBooked() {
        state.rangeStart = null;
        state.rangeEnd = null;
        state.booked = new Set();

        const facilityId = opts.getFacilityId();
        if (facilityId && state.selectedDate) {
            const url = new URL(opts.availabilityUrl, window.location.origin);
            url.searchParams.set('facilityId', facilityId);
            url.searchParams.set('date', isoDate(state.selectedDate));
            if (opts.ignoreBookingId) url.searchParams.set('ignoreBookingId', opts.ignoreBookingId);
            try {
                const resp = await fetch(url);
                const ranges = await resp.json();
                for (const r of ranges) {
                    for (let t = (Math.floor(toMinutes(r.start) / slotMinutes)) * slotMinutes; t < toMinutes(r.end); t += slotMinutes) {
                        state.booked.add(fromMinutes(t));
                    }
                }
            } catch { /* leave booked empty if the request fails - fail open, matching a fresh timeline */ }
        }
        recomputePast();
        repaintTimeline();

        if (pendingInitial) {
            const [s, e] = pendingInitial;
            pendingInitial = null;
            setRange(s, e);
        }
        notify();
    }

    // Real-time behaviour: even without touching anything, slots that tick
    // into the past grey themselves out - so a picker left open across
    // midnight-of-the-hour doesn't let someone submit a time that's already
    // gone. Doesn't re-hit the server, just recomputes locally.
    setInterval(() => {
        const hadStart = state.rangeStart;
        recomputePast();
        // If the in-progress selection just got invalidated by time moving
        // forward, drop it rather than silently keep a now-impossible range.
        if (hadStart && (state.past.has(state.rangeStart) || (state.rangeEnd && state.past.has(state.rangeEnd)))) {
            state.rangeStart = null;
            state.rangeEnd = null;
            notify();
        }
        repaintTimeline();
    }, 60000);

    let pendingInitial = (opts.initialStart && opts.initialEnd) ? [opts.initialStart, opts.initialEnd] : null;

    function notify() {
        const [s, e] = getRange();
        if (s && e) {
            const d = state.selectedDate;
            const label = d.toLocaleDateString(undefined, { weekday: 'short', day: '2-digit', month: 'short', year: 'numeric' });
            selectionLbl.textContent = `Selected: ${label} • ${s} – ${e}`;
            selectionLbl.classList.add('picked');
        } else {
            selectionLbl.textContent = 'Select a date and time above to continue.';
            selectionLbl.classList.remove('picked');
        }
        if (opts.onChange) opts.onChange(state.selectedDate ? isoDate(state.selectedDate) : null, s, e);
    }

    // ---- init ------------------------------------------------------------------
    let initial;
    if (opts.initialDate) {
        const [y, m, d] = opts.initialDate.split('-').map(Number);
        initial = new Date(y, m - 1, d);
    } else {
        initial = new Date(); initial.setHours(0, 0, 0, 0);
    }
    state.selectedDate = initial;
    state.viewYear = initial.getFullYear();
    state.viewMonth = initial.getMonth() + 1;

    buildTimeline();
    renderCalendar();
    refreshBooked();

    return {
        getSelection: () => { const [s, e] = getRange(); return { date: isoDate(state.selectedDate), start: s, end: e }; },
        refresh: refreshBooked
    };
}
