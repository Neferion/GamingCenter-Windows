// I mattoni della finestra. I testi che arrivano da fuori passano sempre da qui, mai come HTML.

import { codice, luogo, t } from "./lingua.js";

const SVG = "http://www.w3.org/2000/svg";

export function el(tipo, proprieta, ...figli) {
    const nodo = document.createElement(tipo);
    for (const [nome, valore] of Object.entries(proprieta ?? {})) {
        if (valore === undefined || valore === null || valore === false) {
            continue;
        }
        if (nome === "class") {
            nodo.className = valore;
        } else if (nome === "dati") {
            Object.assign(nodo.dataset, valore);
        } else if (nome.startsWith("on")) {
            nodo.addEventListener(nome.slice(2), valore);
        } else {
            nodo.setAttribute(nome, valore === true ? "" : valore);
        }
    }
    nodo.append(...figli.flat(2).filter(f => f !== undefined && f !== null && f !== false));
    return nodo;
}

export function segno(nome, classe) {
    const svg = document.createElementNS(SVG, "svg");
    const uso = document.createElementNS(SVG, "use");
    uso.setAttribute("href", `icone/segni.svg#${nome}`);
    svg.setAttribute("aria-hidden", "true");
    if (classe) {
        svg.setAttribute("class", classe);
    }
    svg.append(uso);
    return svg;
}

export function bottone(testo, fai, { icona, tipo = "", ...altro } = {}) {
    return el("button", { class: `bottone ${tipo}`.trim(), onclick: fai, ...altro }, icona && segno(icona), testo);
}

export function gemma(testo, fai, { icona = "avvia", ...altro } = {}) {
    return el("button", { class: "gemma", onclick: fai, ...altro }, el("span", null, segno(icona), testo));
}

/**
 * Un'immagine con le sue riserve: se la prima non arriva prova la seconda, e alla fine lascia il posto a quello che dice riserva.
 * Con riprova la richiede ancora più tardi: se un'immagine che c'era sparisce, quasi sempre è la rete.
 */
export function figura(scelte, { alt = "", pronta, riserva, riprova = false, subito = false } = {}) {
    const img = el("img", { alt, draggable: "false", decoding: "async", loading: subito ? null : "lazy" });
    const buone = scelte.filter(Boolean);
    const attese = riprova && buone.length ? [4000, 15000, 60000] : [];
    let coda = [...buone];
    let alSuoPosto = null;
    const prossima = () => {
        if (coda.length) {
            img.src = coda.shift();
            return;
        }
        if (!alSuoPosto) {
            alSuoPosto = riserva?.() ?? document.createComment("");
            img.replaceWith(alSuoPosto);
            // Fuori dalla pagina le immagini pigre non si caricano
            img.loading = "eager";
        }
        if (attese.length) {
            setTimeout(() => {
                if (alSuoPosto.isConnected) {
                    coda = [...buone];
                    prossima();
                }
            }, attese.shift());
        }
    };
    img.addEventListener("error", prossima);
    img.addEventListener("load", () => {
        alSuoPosto?.replaceWith(img);
        pronta?.(img);
    });
    if (coda.length) {
        prossima();
    } else {
        // Chi l'ha chiesta non l'ha ancora messa nella pagina
        queueMicrotask(prossima);
    }
    return img;
}

export function barra(quanto) {
    const dentro = el("i");
    const nodo = el("div", { class: "barra", role: "progressbar" }, dentro);
    nodo.metti = nuovo => {
        nodo.classList.toggle("ignota", nuovo === null || nuovo === undefined);
        dentro.style.width = nuovo === null || nuovo === undefined ? "" : `${Math.round(nuovo * 1000) / 10}%`;
        if (nuovo === null || nuovo === undefined) {
            nodo.removeAttribute("aria-valuenow");
        } else {
            nodo.setAttribute("aria-valuenow", Math.round(nuovo * 100));
        }
    };
    nodo.metti(quanto);
    return nodo;
}

/** Un pulsante con tre puntini e le sue voci: [testo, icona, cosa fa]. */
export function menu(voci, { nome = t`Altro`, classe = "quadro" } = {}) {
    const elenco = el("ul", { role: "menu", hidden: true });
    const punti = el("button", { class: classe, "aria-label": nome, title: nome, "aria-haspopup": "menu", "aria-expanded": "false" }, segno("altro"));
    const nodo = el("div", { class: "menu" }, punti, elenco);
    const chiudi = () => {
        elenco.hidden = true;
        punti.setAttribute("aria-expanded", "false");
        document.removeEventListener("pointerdown", fuori, true);
    };
    const fuori = e => nodo.contains(e.target) || chiudi();
    elenco.append(...voci.filter(Boolean).map(([testo, icona, fai]) => el("li", { role: "none" },
        el("button", { role: "menuitem", onclick: () => { chiudi(); fai(); } }, segno(icona), testo))));
    punti.addEventListener("click", () => {
        if (!elenco.hidden) {
            chiudi();
            return;
        }
        elenco.hidden = false;
        punti.setAttribute("aria-expanded", "true");
        document.addEventListener("pointerdown", fuori, true);
        elenco.querySelector("button").focus();
    });
    nodo.addEventListener("keydown", e => {
        if (e.key === "Escape" && !elenco.hidden) {
            e.stopPropagation();
            chiudi();
            punti.focus();
        }
    });
    nodo.addEventListener("focusout", e => nodo.contains(e.relatedTarget) || e.relatedTarget === null || chiudi());
    return nodo;
}

// --- Numeri e date, come si dicono ------------------------------------------------------------

const numeri = new Intl.NumberFormat(luogo, { useGrouping: "always" });
const decimi = new Intl.NumberFormat(luogo, { maximumFractionDigits: 1 });
const giornoMese = new Intl.DateTimeFormat(luogo, { day: "numeric", month: "long" });
const giornoMeseAnno = new Intl.DateTimeFormat(luogo, { day: "numeric", month: "long", year: "numeric" });
const mese = new Intl.DateTimeFormat(luogo, { month: "long" });
const oraMinuti = new Intl.DateTimeFormat(luogo, { timeStyle: "short" });

export const conta = quanti => numeri.format(quanti);

export function ore(minuti) {
    if (minuti < 60) {
        return minuti === 1 ? t`1 minuto` : t`${minuti} minuti`;
    }
    const quante = minuti / 60;
    const testo = quante < 10 ? decimi.format(quante) : numeri.format(Math.round(quante));
    return testo === "1" ? t`1 ora` : t`${testo} ore`;
}

export function spazio(byte) {
    return byte >= 1e9 ? `${decimi.format(byte / 1e9)} GB` : `${numeri.format(Math.max(1, Math.round(byte / 1e6)))} MB`;
}

/** Oggi, ieri, 3 giorni fa, a giugno, nel 2024. */
export function quandoFu(secondi) {
    const allora = new Date(secondi * 1000);
    const adesso = new Date();
    const mezzanotte = d => new Date(d.getFullYear(), d.getMonth(), d.getDate());
    const giorni = Math.round((mezzanotte(adesso) - mezzanotte(allora)) / 864e5);
    if (giorni <= 0) {
        return t`oggi`;
    }
    if (giorni === 1) {
        return t`ieri`;
    }
    if (giorni < 14) {
        return t`${giorni} giorni fa`;
    }
    if (giorni < 31) {
        return t`${Math.round(giorni / 7)} settimane fa`;
    }
    if (giorni < 330) {
        const nome = mese.format(allora);
        return nome.startsWith("a") ? t`ad ${nome}` : t`a ${nome}`;
    }
    return t`nel ${allora.getFullYear()}`;
}

// In italiano il primo del mese è l'unico giorno che non si dice con il numero
const primo = testo => codice === "it" ? testo.replace(/^1(?= )/, "1º") : testo;

export function data(secondi) {
    const giorno = new Date(secondi * 1000);
    return primo((giorno.getFullYear() === new Date().getFullYear() ? giornoMese : giornoMeseAnno).format(giorno));
}

/** Un'ora fissata. Sempre con il giorno scritto: «domani» diventerebbe sbagliato, se la pagina resta aperta fino a domani. */
export function quandoSara(secondi) {
    const allora = new Date(secondi * 1000);
    return t`il ${primo(giornoMese.format(allora))} alle ${oraMinuti.format(allora)}`;
}

export const dataIntera = secondi => primo(giornoMeseAnno.format(new Date(secondi * 1000)));

export const maiuscola = testo => testo.charAt(0).toUpperCase() + testo.slice(1);
