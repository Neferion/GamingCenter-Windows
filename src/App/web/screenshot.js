// Gli screenshot della persona: un album per gioco, le foto di un album, e quelle di un gioco dentro la sua scheda.

import { chiedi } from "./ponte.js";
import { luogo, t } from "./lingua.js";
import { bottone, conta, data, el, figura, maiuscola, quandoFu, segno } from "./pezzi.js";
import { guarda } from "./cinema.js";
import { prova, trovaGioco, vai } from "./stato.js";

const quandoEsatto = new Intl.DateTimeFormat(luogo, { day: "numeric", month: "long", year: "numeric", hour: "2-digit", minute: "2-digit" });
const mese = new Intl.DateTimeFormat(luogo, { month: "long", year: "numeric" });
const COME = t`Premi F12 mentre giochi e lo ritrovi qui. Vanno bene anche quelli della NVIDIA App, di AMD, di Xbox Game Bar e dei giochi che hanno un tasto loro.`;

const piccola = chiave => `cattura/${chiave}/piccola`;

function pezzi(album) {
    return album.catture.map(c => ({
        foto: `cattura/${c.chiave}/grande`,
        piccola: piccola(c.chiave),
        nome: quandoEsatto.format(new Date(c.quando * 1000)),
        mostra: () => prova("screenshot.mostra", { chiave: c.chiave }),
    }));
}

function griglia(album, catture) {
    return el("div", { class: "scatti" }, catture.map(c => {
        const quando = quandoEsatto.format(new Date(c.quando * 1000));
        return el("button", { title: quando, "aria-label": t`Screenshot del ${quando}`, onclick: () => guarda(album.nome, pezzi(album), album.catture.indexOf(c)) },
            figura([piccola(c.chiave)], { riserva: () => segno("screenshot") }));
    }));
}

/** Se vengono tutti da un posto solo basta un pulsante, altrimenti ce n'è uno per posto. */
const cartelle = album => album.da.map(({ chiave, nome, quanti }) => bottone(
    album.da.length === 1 ? t`Apri la cartella` : chiave === "Cartella del gioco" ? nome : t`Cartella ${nome}`,
    () => prova("screenshot.cartella", { album: album.chiave, da: chiave }),
    { icona: "cartella", title: quanti === 1 ? t`${nome}: uno screenshot` : t`${nome}: ${conta(quanti)} screenshot` }));

// --- Tutti gli album -----------------------------------------------------------------------------------

function tutti() {
    const riassunto = el("p", null, t`Cerco i tuoi screenshot.`);
    const album = el("div", { class: "album" });
    const altre = el("section", { class: "gruppo", hidden: true });
    const vuoto = el("div", { class: "vuoto-pagina", hidden: true }, el("p", null, COME));

    function mostra(arrivati) {
        const quanti = arrivati.album.reduce((somma, a) => somma + a.quanti, 0);
        riassunto.textContent = quanti ? `${quanti === 1 ? t`Uno in tutto.` : t`${conta(quanti)} in tutto.`} ${t`Li trovo dove li lasciano Steam, la NVIDIA App, AMD, Xbox Game Bar e i giochi.`}` : t`Non ne ho ancora trovati.`;
        vuoto.hidden = quanti > 0;
        album.replaceChildren(...arrivati.album.map(a => el("button", { class: "raccolta", onclick: () => vai(`screenshot/${a.chiave}`) },
            el("span", { class: "pila" }, a.ultimi.map(chiave => figura([piccola(chiave)]))),
            el("span", { class: "nome" }, a.nome),
            el("small", null, a.quanti === 1 ? t`Uno, ${quandoFu(a.quando)}` : t`${conta(a.quanti)}, l'ultimo ${quandoFu(a.quando)}`))));
        altre.hidden = arrivati.cartelle.length === 0;
        altre.replaceChildren(el("h2", null, t`Cartelle che hai aggiunto`), el("div", { class: "regole" }, arrivati.cartelle.map(cartella =>
            el("div", { class: "regola" }, el("div", null, el("p", null, cartella)),
                bottone(t`Togli dall'elenco`, async () => mostraSe(await prova("screenshot.togli", { cartella })), { tipo: "nudo" })))));
    }
    const mostraSe = arrivati => arrivati && mostra(arrivati);
    const rileggi = async () => mostraSe(await prova("screenshot"));

    rileggi();
    return {
        nodo: el("div", { class: "dentro" }, el("header", { class: "titolo" }, el("h1", null, t`I tuoi screenshot`), riassunto,
            el("div", { class: "azioni" }, bottone(t`Aggiungi una cartella`, async () => mostraSe(await prova("screenshot.aggiungi")), { icona: "cartella", title: t`Se li salvi in un posto che non conosco` }))), album, vuoto, altre),
        notizie: { acceso: rileggi, tornata: rileggi },
    };
}

// --- Un album ----------------------------------------------------------------------------------------------

function uno(chiave) {
    const nodo = el("div", { class: "dentro" });
    let firma = "";

    async function rileggi() {
        const album = await prova("screenshot.album", { album: chiave });
        const adesso = album?.catture.map(c => c.chiave).join();
        if (album === undefined || adesso === firma) {
            return;
        }
        firma = adesso;
        if (!album) {
            nodo.replaceChildren(el("header", { class: "titolo" }, el("h1", null, t`Qui non c'è più niente`), el("p", null, t`Questi screenshot sono stati spostati o cancellati.`)),
                bottone(t`Vedi gli altri`, () => vai("screenshot"), { icona: "screenshot" }));
            return;
        }
        const primo = album.catture.at(-1).quando;
        const ultimo = album.catture[0].quando;
        const giorni = data(primo) === data(ultimo) ? t`Scattati tutti ${quandoFu(ultimo)}.`
            : data(ultimo) === data(Date.now() / 1000) ? t`Dal ${data(primo)} a oggi.` : t`Dal ${data(primo)} al ${data(ultimo)}.`;
        const mesi = Map.groupBy(album.catture, c => mese.format(new Date(c.quando * 1000)));
        nodo.replaceChildren(el("header", { class: "titolo" }, el("h1", null, album.nome),
            el("p", null, album.catture.length === 1 ? t`Uno screenshot, scattato ${quandoFu(ultimo)}.` : t`${conta(album.catture.length)} screenshot. ${giorni}`),
            el("div", { class: "azioni" }, trovaGioco(album.gioco) && bottone(t`Vai al gioco`, () => vai(`gioco/${album.gioco}`), { icona: "giochi" }), cartelle(album))),
        ...[...mesi].map(([nome, catture]) => el("section", { class: "gruppo" }, mesi.size > 1 && el("h2", null, maiuscola(nome)), griglia(album, catture))));
    }

    rileggi();
    return { nodo, notizie: { acceso: rileggi, tornata: rileggi } };
}

export const screenshot = chiave => chiave ? uno(chiave) : tutti();

// --- Nella scheda di un gioco ---------------------------------------------------------------------------------

/** Gli ultimi scattati. Se non ce ne sono ancora, resta solo una riga che dice come si fa. */
export function miei(id) {
    const PRIMI = 6;
    const posto = el("section", { hidden: true });
    const nessuno = el("section", { hidden: true }, el("h2", null, t`I tuoi screenshot`), el("p", { class: "piano" }, t`Ancora nessuno.`, " ", COME));
    let firma = "";

    async function rileggi() {
        const album = await chiedi("screenshot.album", { album: String(id) }).catch(() => null);
        posto.hidden = !album;
        nessuno.hidden = Boolean(album) || (trovaGioco(id)?.stato ?? "assente") === "assente";
        const adesso = album?.catture.map(c => c.chiave).join() ?? "";
        if (!album || adesso === firma) {
            return;
        }
        firma = adesso;
        posto.replaceChildren(el("h2", null, t`I tuoi screenshot`), griglia(album, album.catture.slice(0, PRIMI)), el("div", { class: "azioni" },
            album.catture.length > PRIMI && bottone(t`Vedi tutti (${conta(album.catture.length)})`, () => vai(`screenshot/${album.chiave}`), { icona: "screenshot" }), cartelle(album)));
    }

    rileggi();
    return { posto, nessuno, rileggi };
}
