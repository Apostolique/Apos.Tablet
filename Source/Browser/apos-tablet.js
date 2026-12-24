let canvas = null;
let queue = [];
let isDown = false;
let isTouchFromPen = false;
let ownsCursor = false;
let mouseAt = '';

const capture = { capture: true, passive: false };
const listeners = [
    ['pointermove', onMouse],
    ['pointerdown', onPen],
    ['pointermove', onPen],
    ['pointerup', onPen],
    ['pointercancel', onPen],
    ['lostpointercapture', onLostCapture],
    ['touchstart', onTouch],
    ['touchmove', onTouch],
    ['touchend', onTouch],
    ['touchcancel', onTouch]
];

// On `window` and in the capture phase, so this runs ahead of whatever listens on the canvas,
// and a pen that lands right outside of it still counts.
export function open(canvasId) {
    canvas = document.getElementById(canvasId);
    if (!canvas) throw new Error(`There is no element with the id "${canvasId}".`);
    for (const [type, listener] of listeners) window.addEventListener(type, listener, capture);
}

export function close() {
    for (const [type, listener] of listeners) window.removeEventListener(type, listener, capture);
    queue = [];
}

export function drain() {
    const out = queue;
    queue = [];
    out.unshift(ownsCursor ? 1 : 0);
    return out;
}

// A pen that goes away hands the cursor back to the mouse, which reports a move to where the
// mouse already was. Only a move to somewhere new means the mouse is in use.
function onMouse(e) {
    if (e.pointerType !== 'mouse') return;

    const at = `${e.clientX},${e.clientY}`;
    if (mouseAt !== '' && at !== mouseAt) ownsCursor = false;
    mouseAt = at;
}

function onPen(e) {
    if (e.pointerType !== 'pen') return;
    ownsCursor = true;

    const isLifted = e.type === 'pointerup' || e.type === 'pointercancel';
    if (e.type === 'pointerdown') {
        isDown = true;
        // Drops the mouse events the browser would send for the pen, and the focus that comes
        // with them.
        e.preventDefault();
        canvas.focus({ preventScroll: true });
    } else if (isLifted) {
        isDown = false;
    }

    const coalesced = e.type === 'pointermove' && e.getCoalescedEvents ? e.getCoalescedEvents() : [];
    const box = canvas.getBoundingClientRect();
    for (const p of coalesced.length > 0 ? coalesced : [e]) {
        queue.push(
            p.clientX - box.left, p.clientY - box.top, isLifted ? 0 : p.pressure,
            p.tiltX || 0, p.tiltY || 0, p.buttons
        );
    }
}

function onLostCapture(e) {
    if (e.pointerType === 'pen') isDown = false;
}

// Windows sends touches for a pen too. `pointerup` comes before `touchend`, so what
// `touchstart` decides holds for the whole sequence.
function onTouch(e) {
    if (e.type === 'touchstart' && isDown) isTouchFromPen = true;
    if (!isTouchFromPen) return;

    e.preventDefault();
    e.stopImmediatePropagation();
    if (e.touches.length === 0) isTouchFromPen = false;
}
