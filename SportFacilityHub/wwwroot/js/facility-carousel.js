// ============================================================================
// Facility showcase carousel - direct port of widgets.py's ImageCarousel.
//
// Cycles through one slide per facility: either its uploaded photo, or a
// procedurally-generated gradient "card" (colour-coded by category, with a
// per-type icon) when no photo has been uploaded - same idea as assets.py's
// FacilityCardRenderer, just drawn with CSS instead of PIL since we're in a
// browser. Prev/next arrows, click-through dots, optional autoplay that
// pauses on hover, and a click-to-select callback - all mirroring the
// desktop widget's public API (set_slides / show_prev / show_next / go_to).
// ============================================================================

const FACILITY_CATEGORY_GRADIENT = {
    Court: ['#4263eb', '#6e96ff'],
    Studio: ['#0f9478', '#34c7a5'],
    Wellness: ['#eb7c20', '#ffaa4c']
};
const FACILITY_DEFAULT_GRADIENT = ['#5a606e', '#8c92a0'];

const FACILITY_TYPE_ICON = {
    'Basketball Court': '🏀', 'Badminton Court': '🏸', 'Tennis Court': '🎾', 'Squash Court': '🥎',
    'Yoga Studio': '🧘', 'Spin Studio': '🚴', 'Boxing Studio': '🥊',
    'Swimming Pool': '🏊', 'Sauna': '♨️', 'Steam Room': '💨'
};

function createFacilityCarousel(container, opts) {
    // opts: { slides: [{id, name, category, type, location, capacity, imageUrl|null}], width, height, autoplayMs, onSelect }
    const width = opts.width ?? 620;
    const height = opts.height ?? 320;
    const autoplayMs = opts.autoplayMs ?? 0;
    const cssLen = v => (typeof v === 'number' ? `${v}px` : v);

    let slides = opts.slides ?? [];
    let index = 0;
    let paused = false;
    let timer = null;

    container.innerHTML = `
        <div class="fcarousel">
            <button type="button" class="fcarousel-nav prev">&lsaquo;</button>
            <div class="fcarousel-stage" style="width:${cssLen(width)};height:${cssLen(height)};"></div>
            <button type="button" class="fcarousel-nav next">&rsaquo;</button>
        </div>
        <div class="fcarousel-dots"></div>
    `;
    const stage = container.querySelector('.fcarousel-stage');
    const dotsEl = container.querySelector('.fcarousel-dots');
    const prevBtn = container.querySelector('.fcarousel-nav.prev');
    const nextBtn = container.querySelector('.fcarousel-nav.next');

    function gradientFor(category) {
        const [a, b] = FACILITY_CATEGORY_GRADIENT[category] ?? FACILITY_DEFAULT_GRADIENT;
        return `linear-gradient(160deg, ${a}, ${b})`;
    }

    function render() {
        if (!slides.length) {
            stage.innerHTML = `<div class="fcarousel-empty">No facilities to display</div>`;
            dotsEl.innerHTML = '';
            return;
        }
        const s = slides[index];
        const caption = `${s.name} &middot; ${s.location}`;

        if (s.imageUrl) {
            stage.innerHTML = `
                <div class="fcarousel-slide" style="cursor:pointer;">
                    <img src="${s.imageUrl}" alt="${s.name}" />
                    <div class="fcarousel-caption">${caption}</div>
                </div>`;
        } else {
            const icon = FACILITY_TYPE_ICON[s.type] ?? '🏢';
            stage.innerHTML = `
                <div class="fcarousel-slide fcarousel-generated" style="background:${gradientFor(s.category)};cursor:pointer;">
                    <div class="fcarousel-generated-icon">${icon}</div>
                    <div class="fcarousel-generated-meta">
                        <div class="fcarousel-generated-name">${s.name}</div>
                        <div class="fcarousel-generated-sub">${s.type} &middot; Capacity ${s.capacity}</div>
                    </div>
                    <div class="fcarousel-caption">${caption}</div>
                </div>`;
        }
        stage.querySelector('.fcarousel-slide').addEventListener('click', () => {
            if (opts.onSelect) opts.onSelect(s, index);
        });

        dotsEl.innerHTML = slides.map((_, i) =>
            `<span class="fcarousel-dot ${i === index ? 'active' : ''}" data-i="${i}"></span>`
        ).join('');
        dotsEl.querySelectorAll('.fcarousel-dot').forEach(dot => {
            dot.addEventListener('click', () => goTo(parseInt(dot.dataset.i, 10)));
        });
    }

    function goTo(i) {
        if (!slides.length) return;
        index = ((i % slides.length) + slides.length) % slides.length;
        render();
        restartAutoplay();
    }
    function showPrev() { goTo(index - 1); }
    function showNext() { goTo(index + 1); }

    function restartAutoplay() {
        if (timer) clearTimeout(timer);
        if (autoplayMs && slides.length > 1) timer = setTimeout(autoAdvance, autoplayMs);
    }
    function autoAdvance() {
        if (!paused && slides.length) { index = (index + 1) % slides.length; render(); }
        timer = setTimeout(autoAdvance, autoplayMs);
    }

    prevBtn.addEventListener('click', showPrev);
    nextBtn.addEventListener('click', showNext);
    stage.addEventListener('mouseenter', () => paused = true);
    stage.addEventListener('mouseleave', () => paused = false);

    render();
    restartAutoplay();

    return {
        setSlides(newSlides) {
            index = (newSlides.length === slides.length) ? index : 0;
            slides = newSlides;
            index = Math.min(index, Math.max(slides.length - 1, 0));
            render();
            restartAutoplay();
        },
        goTo,
        showPrev,
        showNext
    };
}
