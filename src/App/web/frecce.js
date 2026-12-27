// Muoversi senza mouse: con le frecce della tastiera e con un controller.

const CHI = "button:not([disabled]):not([tabindex='-1']), select, input, video[controls]";
const VERSI = { ArrowUp: [0, -1], ArrowDown: [0, 1], ArrowLeft: [-1, 0], ArrowRight: [1, 0] };

/** La finestrella che sta sopra a tutte: nella pagina sono in ordine, dalla più bassa alla più alta. */
export const sopra = () => [...document.querySelectorAll("dialog[open]")].at(-1);

const dove = () => sopra() ?? document.body;

let tasti = false;
addEventListener("pointerdown", () => { tasti = false; }, true);
addEventListener("keydown", () => { tasti = true; }, true);

/** Vero se l'ultima cosa toccata è la tastiera o il controller, falso se è il mouse. */
export const conITasti = () => tasti;

/** Il bordo si deve vedere anche dopo aver usato il mouse: a muoversi è chi ha in mano il controller. */
export const metti = nodo => nodo?.focus({ focusVisible: true, preventScroll: true });

/** Porta il fuoco sul pulsante più vicino in quella direzione. Falso se da quella parte non c'è niente. */
function muovi([x, y]) {
    const qui = document.activeElement;
    const tutti = [...dove().querySelectorAll(CHI)].filter(n => n.checkVisibility({ visibilityProperty: true }));
    if (!qui || qui === document.body || !dove().contains(qui) || !tutti.includes(qui)) {
        const primo = tutti.find(n => n.closest("main")) ?? tutti[0];
        metti(primo);
        return Boolean(primo);
    }
    const da = qui.getBoundingClientRect();
    let meglio = null;
    let distanza = Infinity;
    for (const nodo of tutti) {
        if (nodo === qui) {
            continue;
        }
        const a = nodo.getBoundingClientRect();
        // Quanto è lontano nella direzione scelta, da bordo a bordo, e quanto è storto
        const avanti = x > 0 ? a.left - da.right : x < 0 ? da.left - a.right : y > 0 ? a.top - da.bottom : da.top - a.bottom;
        const centro = x ? (a.left + a.right - da.left - da.right) * x : (a.top + a.bottom - da.top - da.bottom) * y;
        if (centro <= 1 || avanti < -Math.min(x ? da.width : da.height, x ? a.width : a.height) * 0.6) {
            continue;
        }
        const storto = x ? Math.max(0, a.top - da.bottom, da.top - a.bottom) : Math.max(0, a.left - da.right, da.left - a.right);
        const fuori = x ? Math.abs(a.top + a.bottom - da.top - da.bottom) / 2 : Math.abs(a.left + a.right - da.left - da.right) / 2;
        const punti = Math.max(0, avanti) + storto * 4 + fuori * 0.25;
        if (punti < distanza) {
            distanza = punti;
            meglio = nodo;
        }
    }
    metti(meglio);
    meglio?.scrollIntoView({ block: "nearest", inline: "nearest" });
    return Boolean(meglio);
}

addEventListener("keydown", e => {
    const verso = VERSI[e.key];
    if (!verso || e.altKey || e.ctrlKey || e.metaKey || e.shiftKey || e.defaultPrevented || e.target.closest?.("input, select, video")) {
        return;
    }
    if (muovi(verso)) {
        e.preventDefault();
    }
});

// --- Controller --------------------------------------------------------------------------------------

/** I pulsanti di un controller qualunque: A conferma, B torna indietro, LB e RB cambiano sezione, Y cerca. */
export function controller({ indietro, sezione, cerca }) {
    const premuti = new Set();
    let ripeti = 0;
    let ultimo = "";
    let gira = 0;

    const giro = adesso => {
        gira = requestAnimationFrame(giro);
        const pad = navigator.getGamepads().find(p => p?.connected && p.mapping === "standard");
        if (!pad || !document.hasFocus()) {
            premuti.clear();
            return;
        }
        const appena = (n, fai) => {
            const giu = pad.buttons[n]?.pressed;
            if (giu && !premuti.has(n)) {
                premuti.add(n);
                tasti = true;
                fai();
            } else if (!giu) {
                premuti.delete(n);
            }
        };
        appena(0, () => {
            const qui = document.activeElement;
            if (qui?.tagName === "VIDEO") {
                qui.paused ? qui.play() : qui.pause();
            } else {
                qui?.click();
            }
        });
        appena(1, indietro);
        appena(3, cerca);
        appena(4, () => sezione(-1));
        appena(5, () => sezione(1));
        const [x, y] = pad.axes;
        const verso = pad.buttons[12]?.pressed || y < -0.6 ? "ArrowUp" : pad.buttons[13]?.pressed || y > 0.6 ? "ArrowDown"
            : pad.buttons[14]?.pressed || x < -0.6 ? "ArrowLeft" : pad.buttons[15]?.pressed || x > 0.6 ? "ArrowRight" : "";
        // Tenendo premuto si ripete, prima piano e poi più svelto
        if (verso && (verso !== ultimo || adesso > ripeti)) {
            ripeti = adesso + (verso === ultimo ? 110 : 380);
            const bersaglio = document.activeElement ?? document.body;
            const tasto = new KeyboardEvent("keydown", { key: verso, bubbles: true, cancelable: true });
            if (bersaglio.dispatchEvent(tasto) && bersaglio.tagName === "VIDEO") {
                bersaglio.currentTime += verso === "ArrowRight" ? 5 : verso === "ArrowLeft" ? -5 : 0;
            }
        }
        ultimo = verso;
    };
    const accendi = () => {
        cancelAnimationFrame(gira);
        gira = 0;
        if (navigator.getGamepads().some(p => p?.connected)) {
            gira = requestAnimationFrame(giro);
        }
    };
    addEventListener("gamepadconnected", accendi);
    addEventListener("gamepaddisconnected", accendi);
    accendi();
}
