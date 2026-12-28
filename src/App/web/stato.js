// Quello che la finestra sa, e le cose che si fanno da più di una pagina.

import { chiedi } from "./ponte.js";
import { t } from "./lingua.js";
import { el, segno } from "./pezzi.js";

export const stato = {
    giochi: { ceSteam: true, completa: false, giochi: [] },
    programmi: new Map(),
    controllato: false,
    guaio: null,
    driver: null,
    // La versione nuova di questo programma, se è uscita
    nuova: null,
    sezioni: [],
    scelte: { trailer: true, riduci: true, riducendo: "chiedi", chiudendo: "chiedi", avvisi: true, volume: 60 },
    pc: {},
    acceso: 0,
};

export function mettiProgrammi(arrivati) {
    stato.programmi = new Map(arrivati.elenco.map(p => [p.id, p]));
    stato.controllato = arrivati.controllato;
    stato.guaio = arrivati.guaio ?? null;
}

export const trovaGioco = id => stato.giochi.giochi.find(g => g.id === id);

export const vociCatalogo = () => stato.sezioni.flatMap(s => s.gruppi.flatMap(g => g.programmi.map(p => ({ ...p, sezione: s.id }))));

export const vecchi = () => vociCatalogo().filter(p => stato.programmi.get(p.id)?.presenza === "daAggiornare");

/** Quante cose ci sono da aggiornare: i programmi, il driver della scheda video e il Gaming Center stesso. */
export const quantiVecchi = () => vecchi().length + (stato.driver?.vecchio ? 1 : 0) + (stato.nuova ? 1 : 0);

export const vai = dove => { location.hash = `#/${dove}`; };

export const elenca = nomi => nomi.length < 2 ? nomi.join("") : t`${nomi.slice(0, -1).join(", ")} e ${nomi.at(-1)}`;

/** Cambia una scelta e la ricorda. Vero se è andata. */
export async function scegli(nuove) {
    const adesso = await prova("scelte", nuove);
    if (adesso) {
        stato.scelte = adesso;
        document.dispatchEvent(new Event("scelte"));
    }
    return Boolean(adesso);
}

export const calma = matchMedia("(prefers-reduced-motion: reduce)");

/** Fa una cosa e, se va storta, dice perché con le parole del motore. */
export async function prova(comando, dati) {
    try {
        return await chiedi(comando, dati);
    } catch (errore) {
        avvisa(errore.message, { male: true });
        return undefined;
    }
}

export function avvisa(testo, { male = false, dura = male ? 9000 : 5000 } = {}) {
    const chiudi = () => nodo.remove();
    const nodo = el("div", { class: `avviso${male ? " male" : ""}` }, segno(male ? "attenzione" : "fatto"), el("p", null, testo),
        el("button", { class: "quadro", "aria-label": t`Chiudi l'avviso`, onclick: chiudi }, segno("ferma")));
    const posto = document.getElementById("avvisi");
    posto.append(nodo);
    while (posto.children.length > 3) {
        posto.firstChild.remove();
    }
    setTimeout(chiudi, dura);
}

/** Una domanda con due risposte. Promette vero se la persona dice di sì. */
export function chiediConferma(titolo, testo, si) {
    const finestra = document.getElementById("domanda");
    return new Promise(rispondi => {
        const bottoneNo = el("button", { class: "bottone", value: "no" }, t`Annulla`);
        finestra.replaceChildren(el("form", { method: "dialog" }, el("h2", null, titolo), el("p", null, testo),
            el("div", { class: "azioni" }, bottoneNo, el("button", { class: "bottone oro", value: "si" }, si))));
        finestra.returnValue = "no";
        finestra.addEventListener("close", () => rispondi(finestra.returnValue === "si"), { once: true });
        finestra.showModal();
        bottoneNo.focus();
    });
}
