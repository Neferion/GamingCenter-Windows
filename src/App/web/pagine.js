// Le pagine. Ognuna dà un nodo da mostrare, e sa rifarsi quando arriva una notizia dal motore.

import { chiedi } from "./ponte.js";
import { barra, bottone, conta, data, dataIntera, el, figura, maiuscola, menu, ore, quandoFu, segno, spazio } from "./pezzi.js";
import { claude } from "./claude.js";
import { Palco } from "./palco.js";
import { apriCinema, pellicola } from "./cinema.js";
import { miei } from "./screenshot.js";
import { avvisa, calma, chiediConferma, elenca, prova, quantiVecchi, scegli, stato, trovaGioco, vai, vecchi, vociCatalogo } from "./stato.js";

// --- Pezzi comuni --------------------------------------------------------------------------------

/** Un elenco che si aggiorna toccando solo le voci cambiate: niente sfarfallii, e il fuoco resta dov'era. */
function vivo(contenitore, chiave, firma, crea) {
    let nodi = new Map();
    return elenco => {
        const nuovi = new Map();
        for (const cosa of elenco) {
            const gia = nodi.get(chiave(cosa));
            const adesso = firma(cosa);
            if (gia?.firma === adesso) {
                nuovi.set(chiave(cosa), gia);
                continue;
            }
            const nodo = crea(cosa);
            if (gia) {
                const aFuoco = gia.nodo.contains(document.activeElement);
                gia.nodo.replaceWith(nodo);
                if (aFuoco) {
                    nodo.focus({ preventScroll: true });
                }
            }
            nuovi.set(chiave(cosa), { nodo, firma: adesso });
        }
        let i = 0;
        for (const { nodo } of nuovi.values()) {
            if (contenitore.children[i] !== nodo) {
                contenitore.insertBefore(nodo, contenitore.children[i] ?? null);
            }
            i++;
        }
        while (contenitore.children.length > i) {
            contenitore.lastChild.remove();
        }
        nodi = nuovi;
    };
}

function scaffale(titolo, testo, azione) {
    const fila = el("div", { class: "fila" });
    const spingi = verso => fila.scrollBy({ left: verso * fila.clientWidth * 0.8, behavior: calma.matches ? "auto" : "smooth" });
    const sinistra = el("button", { class: "scorri sinistra", tabindex: "-1", "aria-hidden": "true", hidden: true, onclick: () => spingi(-1) }, segno("indietro"));
    const destra = el("button", { class: "scorri destra", tabindex: "-1", "aria-hidden": "true", hidden: true, onclick: () => spingi(1) }, segno("avanti"));
    const frecce = () => {
        sinistra.hidden = fila.scrollLeft < 8;
        destra.hidden = fila.scrollLeft + fila.clientWidth > fila.scrollWidth - 8;
        const carta = fila.querySelector(".carta");
        if (carta) {
            sinistra.style.top = destra.style.top = `${fila.offsetTop + 5 + carta.offsetHeight / 2}px`;
        }
    };
    fila.addEventListener("scroll", frecce, { passive: true });
    new ResizeObserver(frecce).observe(fila);
    new MutationObserver(frecce).observe(fila, { childList: true });
    const nodo = el("section", { class: "scaffale" }, titolo && el("header", null, el("h2", null, titolo), testo && el("p", null, testo), azione), fila, sinistra, destra);
    return { nodo, fila };
}

const segnoDi = gioco => stato.acceso === gioco.id ? ["avvia", "In corso"]
    : { daAggiornare: ["rombo-mezzo", "Da aggiornare"], inArrivo: ["installa", "In arrivo"], inPausa: ["pausa", "In pausa"] }[gioco.stato];

const firmaCopertina = g => [g.nome, g.stato, Math.round((g.avanzamento ?? 0) * 100), g.copertina, stato.acceso === g.id, g.minuti, g.ultima].join();

function copertina(gioco, { sotto, ...proprieta }) {
    const marca = segnoDi(gioco);
    return el("button", { class: `copertina${gioco.stato === "assente" ? " assente" : ""}`, "aria-label": gioco.nome, title: sotto ? null : gioco.nome, ...proprieta },
        el("span", { class: "carta" },
            figura(gioco.copertina, { riprova: true, riserva: () => el("span", { class: "scritta" }, gioco.nome) }),
            marca && el("span", { class: "segno", title: marca[1] }, segno(marca[0])),
            gioco.stato === "inArrivo" && barra(gioco.avanzamento ?? null)),
        sotto && el("span", { class: "sotto" }, el("span", { class: "nome" }, gioco.nome), el("small", null, sotto)));
}

function prezzo(articolo) {
    if (articolo.mio) {
        return el("span", { class: "prezzo" }, articolo.mio === "assente" ? "Ce l'hai" : "Installato");
    }
    if (articolo.gratis) {
        return el("span", { class: "prezzo" }, articolo.atteso ? "In arrivo" : "Gratis");
    }
    if (articolo.atteso && articolo.uscita) {
        return el("span", { class: "prezzo" }, data(articolo.uscita));
    }
    return articolo.prezzo && el("span", { class: "prezzo" }, articolo.prezzo.sconto > 0 && el("s", null, articolo.prezzo.pieno), el("b", null, articolo.prezzo.testo));
}

function locandina(articolo) {
    const carta = el("span", { class: "carta" }, figura([articolo.manifesto], { riprova: true }));
    let video = null;
    let attesa = 0;
    const comincia = () => {
        if (!articolo.assaggio || calma.matches || video) {
            return;
        }
        attesa = setTimeout(() => {
            video = el("video", { loop: true, playsinline: true, disablepictureinpicture: true });
            video.muted = true;
            video.addEventListener("playing", () => video?.classList.add("acceso"));
            video.src = articolo.assaggio;
            carta.append(video);
            video.play().catch(() => { });
        }, 220);
    };
    const smetti = () => {
        clearTimeout(attesa);
        video?.remove();
        video = null;
    };
    return el("button", { class: "locandina", onclick: () => vai(`gioco/${articolo.id}`), onpointerenter: comincia, onpointerleave: smetti, onfocus: comincia, onblur: smetti },
        carta, el("span", { class: "sotto" }, el("span", { class: "nome" }, articolo.nome), prezzo(articolo)));
}

const titolo = (testo, spiega) => el("header", { class: "titolo" }, el("h1", null, testo), spiega && el("p", null, spiega));

const nota = (icona, testo, ...azioni) => el("div", { class: "nota" }, segno(icona), el("p", null, testo), azioni);

let vetrine = null;
const chiediVetrine = () => vetrine ??= chiedi("scopri").catch(errore => {
    vetrine = null;
    throw errore;
});

// --- Inizio ----------------------------------------------------------------------------------------

export function inizio() {
    const palco = new Palco();
    const { nodo: recenti, fila } = scaffale();
    const note = el("div");
    const altro = el("div");
    const nodo = el("div", { class: "strisce" }, palco.nodo, recenti, note, altro);
    let scelto = 0;
    let notaDi = "";

    const scegli = id => {
        scelto = id;
        fila.querySelectorAll("[aria-pressed]").forEach(c => c.setAttribute("aria-pressed", Number(c.dataset.id) === id));
        palco.mostra(trovaGioco(id));
    };
    const metti = vivo(fila, g => g.id, firmaCopertina, gioco => copertina(gioco, {
        "aria-pressed": String(gioco.id === scelto),
        dati: { id: gioco.id },
        // Il primo clic lo porta sul palco, il secondo apre la scheda. Da tastiera e controller basta arrivarci
        onclick: () => gioco.id === scelto ? vai(`gioco/${gioco.id}`) : scegli(gioco.id),
        onfocus: e => e.target.matches(":focus-visible") && gioco.id !== scelto && scegli(gioco.id),
    }));

    function daMostrare() {
        const miei = stato.giochi.giochi;
        const arrivo = miei.filter(inViaggio);
        const pronti = miei.filter(g => g.stato === "pronto" || g.stato === "daAggiornare");
        const passati = pronti.length + arrivo.length < 6 ? miei.filter(g => g.stato === "assente" && g.ultima > 0) : [];
        return [...pronti.slice(0, 1), ...arrivo, ...pronti.slice(1), ...passati].slice(0, 16);
    }

    function aggiorna() {
        const giochi = daMostrare();
        recenti.hidden = giochi.length === 0;
        if (giochi.length) {
            if (!giochi.some(g => g.id === scelto)) {
                scelto = giochi[0].id;
            }
            metti(giochi);
            scegli(scelto);
        } else if (!stato.giochi.ceSteam) {
            palco.mostraMessaggio("Cosa giochi oggi?", "Su questo PC Steam non c'è ancora. Installalo da qui, entra con il tuo account, e i tuoi giochi compaiono in questa pagina.",
                () => bottoniDi("steam"), firmaDi("steam"));
        } else {
            palco.mostraMessaggio("Cosa giochi oggi?", "Steam c'è, ma non ha ancora giochi. Aprilo ed entra con il tuo account, oppure guarda cosa va forte in questi giorni.",
                () => [...bottoniDi("steam"), bottone("Scopri", () => vai("scopri"), { icona: "guida" })], firmaDi("steam"));
        }
        const daFare = vecchi().filter(p => !inCorso(stato.programmi.get(p.id).lavoro));
        const firma = daFare.map(p => p.id).join();
        if (firma !== notaDi) {
            notaDi = firma;
            note.replaceChildren(...[daFare.length > 0 && nota("rombo-mezzo",
                daFare.length === 1 ? `C'è un aggiornamento per ${daFare[0].nome}.` : `Ci sono aggiornamenti per ${elenca(daFare.map(p => p.nome))}.`,
                bottone(daFare.length === 1 ? "Aggiorna" : "Aggiorna tutto", () => prova("programmi.aggiorna")))].filter(Boolean));
        }
    }

    chiediVetrine().then(arrivate => {
        const scelte = stato.giochi.giochi.length ? arrivate.slice(0, 1) : arrivate;
        altro.replaceChildren(...scelte.map(v => {
            const s = scaffale(v.titolo, v.testo, bottone("Scopri", () => vai("scopri"), { tipo: "nudo" }));
            s.fila.append(...v.giochi.map(locandina));
            return s.nodo;
        }));
    }).catch(() => { });

    aggiorna();
    return { nodo, notizie: { giochi: aggiorna, programmi: aggiorna, lavoro: aggiorna, acceso: aggiorna }, chiudi: () => palco.distruggi() };
}

/** I pulsanti di un programma fuori dalla sua pagina: qui per installare o aprire Steam. */
const firmaDi = id => `${stato.programmi.get(id)?.presenza} ${inCorso(stato.programmi.get(id)?.lavoro)}`;

function bottoniDi(id) {
    const programma = stato.programmi.get(id);
    if (inCorso(programma?.lavoro)) {
        return [bottone("Lo sto installando", () => vai("negozi"), { tipo: "oro", icona: "installa" })];
    }
    return programma?.presenza === "assente"
        ? [bottone("Installa Steam", () => prova("programma.installa", { id }), { tipo: "oro", icona: "installa" })]
        : [bottone("Apri Steam", () => prova("programma.apri", { id }), { tipo: "oro", icona: "avvia" })];
}

// --- I tuoi giochi ------------------------------------------------------------------------------------

const inViaggio = gioco => gioco.stato === "inArrivo" || gioco.stato === "inPausa";
const FILTRI = { tutti: "Tutti", qui: "Installati", altrove: "Da installare" };
const ORDINI = {
    // Quelli in arrivo davanti: sono i più recenti di tutti
    ultimi: ["Giocati di recente", (a, b) => inViaggio(b) - inViaggio(a) || b.ultima - a.ultima || a.nome.localeCompare(b.nome, "it")],
    nome: ["Nome", (a, b) => a.nome.localeCompare(b.nome, "it", { numeric: true })],
    ore: ["Tempo di gioco", (a, b) => b.minuti - a.minuti],
    spazio: ["Spazio su disco", (a, b) => b.spazio - a.spazio],
};
let filtro = "tutti";
let ordine = "ultimi";

export function giochi() {
    const griglia = el("div", { class: "griglia" });
    const riassunto = el("p");
    const vuoto = el("div", { class: "vuoto-pagina", hidden: true });
    let firmaVuoto = "";
    const filtri = el("div", { class: "scelta", role: "group", "aria-label": "Quali giochi" }, Object.entries(FILTRI).map(([id, nome]) =>
        el("button", { dati: { id }, onclick: () => { filtro = id; aggiorna(); } }, nome)));
    const scelta = el("select", { onchange: e => { ordine = e.target.value; aggiorna(); } },
        Object.entries(ORDINI).map(([id, [nome]]) => el("option", { value: id, selected: id === ordine }, nome)));
    const strumenti = el("div", { class: "strumenti" }, filtri, el("label", null, "Ordina per", scelta));
    const metti = vivo(griglia, g => g.id, g => `${firmaCopertina(g)} ${ordine}`, gioco => copertina(gioco, { sotto: sottotitolo(gioco), onclick: () => vai(`gioco/${gioco.id}`) }));

    function aggiorna() {
        const tutti = stato.giochi.giochi;
        const qui = tutti.filter(g => g.stato !== "assente");
        const scelti = (filtro === "qui" ? qui : filtro === "altrove" ? tutti.filter(g => g.stato === "assente") : [...tutti]).sort(ORDINI[ordine][1]);
        filtri.querySelectorAll("button").forEach(b => b.setAttribute("aria-pressed", String(b.dataset.id === filtro)));
        const peso = qui.reduce((somma, g) => somma + g.spazio, 0);
        riassunto.textContent = tutti.length === 0 ? "" : `${qui.length === 1 ? "Uno installato" : `${conta(qui.length)} installati`}, che occupano ${spazio(peso)}. `
            + `In tutto ne conosco ${conta(tutti.length)}.${stato.giochi.completa ? "" : " Sto ancora chiedendo a Steam nomi e copertine."}`;
        strumenti.hidden = tutti.length === 0;
        metti(scelti);
        const firma = scelti.length ? "" : `${tutti.length > 0} ${stato.giochi.ceSteam} ${firmaDi("steam")}`;
        if (firma !== firmaVuoto) {
            firmaVuoto = firma;
            vuoto.hidden = scelti.length > 0;
            vuoto.replaceChildren(...(scelti.length ? [] : seVuoto(tutti.length > 0)));
        }
    }

    function seVuoto(filtrati) {
        if (filtrati) {
            return [el("p", null, "Con questo filtro non resta nessun gioco."), bottone("Mostra tutti", () => { filtro = "tutti"; aggiorna(); })];
        }
        return [el("p", null, stato.giochi.ceSteam ? "Steam c'è, ma non ha ancora giochi. Aprilo ed entra con il tuo account."
            : "I giochi arrivano da Steam, che su questo PC non c'è ancora."), ...bottoniDi("steam")];
    }

    aggiorna();
    return {
        nodo: el("div", { class: "dentro" }, el("header", { class: "titolo" }, el("h1", null, "I tuoi giochi"), riassunto), strumenti, griglia, vuoto),
        notizie: { giochi: aggiorna, acceso: aggiorna, programmi: aggiorna },
    };
}

function sottotitolo(gioco) {
    if (gioco.stato === "inArrivo") {
        return gioco.avanzamento ? `In arrivo, ${Math.round(gioco.avanzamento * 100)}%` : "In arrivo";
    }
    if (gioco.stato === "inPausa") {
        return "Download in pausa";
    }
    if (ordine === "spazio" && gioco.spazio) {
        return spazio(gioco.spazio);
    }
    if (ordine === "ore" && gioco.minuti) {
        return ore(gioco.minuti);
    }
    return gioco.ultima ? maiuscola(quandoFu(gioco.ultima)) : gioco.stato === "assente" ? "Mai giocato" : "Mai aperto";
}

// --- La scheda di un gioco --------------------------------------------------------------------------------

export function gioco(id) {
    id = Number(id);
    const palco = new Palco({ intero: true });
    const corpo = el("div", { class: "scheda" });
    const nodo = el("div", { class: "strisce" }, palco.nodo, corpo);
    let scheda = null;

    const aggiorna = () => {
        const mio = trovaGioco(id);
        if (mio) {
            palco.mostra(mio);
        } else if (scheda?.articolo) {
            palco.mostraArticolo(scheda.articolo, scheda.logo);
        }
        if (scheda) {
            fatti?.replaceWith(fatti = dati(mio, scheda.articolo));
        }
    };
    let fatti = null;
    const scatti = miei(id);

    chiedi("gioco.scheda", { id }).then(arrivata => {
        scheda = arrivata;
        const { articolo } = scheda;
        const pezzi = articolo ? pellicola(articolo) : [];
        fatti = el("dl");
        corpo.replaceChildren(el("div", null,
            scheda.guaio && nota("attenzione", scheda.guaio),
            articolo?.descrizione && el("section", null, el("p", { class: "racconto" }, articolo.descrizione)),
            scatti.posto,
            pezzi.length > 0 && media(id, pezzi),
            scatti.nessuno,
            novita(id)), fatti);
        aggiorna();
    }).catch(errore => {
        if (trovaGioco(id)) {
            corpo.replaceChildren(nota("attenzione", errore.message));
        } else {
            palco.mostraMessaggio("Questo gioco non si trova", errore.message, () => [bottone("Torna indietro", () => history.back(), { icona: "indietro" })]);
        }
    });

    aggiorna();
    const cambiato = () => {
        aggiorna();
        scatti.rileggi();
    };
    return { nodo, notizie: { giochi: aggiorna, acceso: cambiato, tornata: scatti.rileggi }, chiudi: () => palco.distruggi() };
}

function media(id, pezzi) {
    const PRIMI = 9;
    const griglia = el("div", { class: "media" });
    const metti = quanti => griglia.replaceChildren(...pezzi.slice(0, quanti).map((p, i) =>
        el("button", { onclick: () => apriCinema(id, i), "aria-label": p.nome, title: p.nome },
            figura([i === 0 ? p.fermo ?? p.foto : p.fermo ?? p.piccola]), p.video && el("span", { class: "gioca" }, segno("avvia")))));
    metti(PRIMI);
    const resto = pezzi.length > PRIMI && bottone(`Mostra tutti e ${pezzi.length}`, () => { metti(pezzi.length); resto.remove(); }, { tipo: "nudo" });
    return el("section", null, el("h2", null, pezzi[0].video ? "Trailer e foto" : "Foto"), griglia, resto);
}

function novita(id) {
    const posto = el("section", { hidden: true });
    chiedi("gioco.novita", { id }).then(arrivate => {
        if (!arrivate.length) {
            return;
        }
        posto.hidden = false;
        posto.append(el("h2", null, "Le ultime notizie di chi lo fa"), el("div", { class: "novita" }, arrivate.map(n =>
            el("button", { onclick: () => prova("gioco.annuncio", { indirizzo: n.indirizzo }) },
                el("b", null, n.titolo), el("small", null, dataIntera(n.quando)), el("p", null, n.testo)))));
    }).catch(() => { });
    return posto;
}

function dati(mio, articolo) {
    const voce = (nome, ...cosa) => cosa.some(Boolean) && el("div", null, el("dt", null, nome), el("dd", null, cosa));
    const { giudizio, sviluppatori = [], editori = [] } = articolo ?? {};
    const soliti = sviluppatori.join() === editori.join();
    return el("dl", { class: "fatti" },
        mio?.minuti > 0 && voce("Tempo di gioco", ore(mio.minuti), mio.recenti > 0 && `, di cui ${ore(mio.recenti)} nelle ultime due settimane`),
        mio?.spazio > 0 && voce("Spazio su disco", spazio(mio.spazio)),
        !mio && articolo && voce("Prezzo", prezzo(articolo)),
        giudizio && voce("Recensioni", giudizio.percento > 0 ? `${giudizio.testo}: ${giudizio.percento}% su ${conta(giudizio.quanti)}` : giudizio.testo),
        articolo?.uscita > 0 && voce(articolo.atteso ? "Uscita prevista" : "Uscito il", dataIntera(articolo.uscita)),
        sviluppatori.length > 0 && voce(soliti ? "Lo fa" : "Sviluppato da", elenca(sviluppatori)),
        !soliti && editori.length > 0 && voce("Pubblicato da", elenca(editori)),
        articolo?.etichette.length > 0 && voce("Genere", el("span", { class: "etichette" }, articolo.etichette.map(e => el("span", null, e)))));
}

// --- Scopri -------------------------------------------------------------------------------------------------

export function scopri() {
    const corpo = el("div");
    const riempi = () => {
        corpo.replaceChildren(el("p", { class: "dentro" }, "Chiedo a Steam cosa va forte."));
        chiediVetrine().then(arrivate => corpo.replaceChildren(...arrivate.map(v => {
            const s = scaffale(v.titolo, v.testo);
            s.fila.append(...v.giochi.map(locandina));
            return s.nodo;
        }))).catch(errore => corpo.replaceChildren(el("div", { class: "dentro vuoto-pagina" }, el("p", null, errore.message), bottone("Riprova", riempi, { icona: "aggiorna" }))));
    };
    riempi();
    return {
        nodo: el("div", { class: "strisce" }, el("div", { class: "dentro testa-scopri" }, titolo("Scopri", "Cosa va forte su Steam. Passaci sopra per vedere un assaggio, aprilo per il trailer intero.")), corpo),
    };
}

// --- Programmi ------------------------------------------------------------------------------------------------

const RISERVA = { negozi: "negozio-blu", mod: "mod", strumenti: "strumento", emulatori: "emulatore", cloud: "nube-blu", ia: "ai" };
const inCorso = lavoro => lavoro && ["attesa", "scarico", "installo", "tolgo"].includes(lavoro.fase);

export function comeVa(lavoro) {
    const scarico = lavoro.tutti > 0 ? `carico ${Math.round(lavoro.fatti / 1e6)} di ${Math.round(lavoro.tutti / 1e6)} MB` : "carico";
    if (lavoro.prima) {
        // Windows chiede il permesso anche per questo: meglio che si sappia da dove arriva
        return `Prima gli serve ${lavoro.prima}: ${lavoro.fase === "scarico" ? `s${scarico}` : "lo installo"}`;
    }
    switch (lavoro.fase) {
        case "attesa":
            return "In fila";
        case "scarico":
            return `S${scarico}`;
        case "tolgo":
            return "Disinstallo";
        default:
            return lavoro.cosa === "aggiorna" ? "Aggiorno" : "Installo";
    }
}

export const quanto = lavoro => lavoro.fase === "scarico" && lavoro.tutti > 0 ? lavoro.fatti / lavoro.tutti : null;

export function icona(programma, sezione) {
    const dentro = stato.programmi.get(programma.id)?.presenza;
    const mia = dentro === "presente" || dentro === "daAggiornare" ? "si" : "no";
    return figura([`programma/${programma.id}?installato=${mia}`, `icone/${RISERVA[sezione]}.svg`]);
}

/** Il nome con il suo rombo, che sta attaccato all'ultima parola: se il nome va a capo, ci va con lei. */
function intitola(nome, testo, marca, vuoto = false) {
    if (!marca) {
        nome.replaceChildren(testo);
        return;
    }
    const rombo = segno(marca[0], vuoto ? "vuoto" : null);
    rombo.removeAttribute("aria-hidden");
    rombo.setAttribute("role", "img");
    rombo.setAttribute("aria-label", marca[1]);
    const ultima = testo.lastIndexOf(" ") + 1;
    nome.replaceChildren(testo.slice(0, ultima), el("span", { class: "unito" }, testo.slice(ultima), rombo));
}

function riga(programma, sezione) {
    const immagine = el("span");
    const nome = el("p", { class: "nome" });
    const testo = el("p", { class: "testo" });
    const avanza = barra(null);
    const fare = el("div", { class: "fare" });
    const nodo = el("article", { class: "programma" }, immagine, el("div", null, nome, testo, avanza), fare);
    let figuraMessa = null;
    let firma = "";
    let ritratto = immagine;

    const fai = (comando, dati = { id: programma.id }) => () => prova(comando, dati);

    nodo.aggiorna = () => {
        const s = stato.programmi.get(programma.id) ?? { presenza: "assente" };
        const { lavoro } = s;
        const lavora = inCorso(lavoro);
        const installato = s.presenza === "presente" || s.presenza === "daAggiornare";
        avanza.hidden = !lavora;
        if (lavora) {
            avanza.metti(quanto(lavoro));
        }
        testo.classList.toggle("male", lavoro?.fase === "fallito");
        testo.textContent = lavora ? comeVa(lavoro) + (lavoro.fase === "tolgo" ? ". Se si apre una finestra, finisci da lì." : "")
            : lavoro?.fase === "fallito" ? lavoro.messaggio
                : lavoro?.fase === "finito" && lavoro.messaggio ? lavoro.messaggio
                    : s.presenza === "daAggiornare" ? `Hai la ${s.versione}, è uscita la ${s.ultima}.` : racconta(programma, s);
        if (figuraMessa !== installato) {
            figuraMessa = installato;
            const nuova = icona(programma, sezione);
            ritratto.replaceWith(nuova);
            ritratto = nuova;
        }
        const adesso = [s.presenza, s.siApre, lavora && lavoro.fase, lavoro?.fase === "fallito"].join();
        if (adesso === firma) {
            return;
        }
        firma = adesso;
        const marca = { presente: ["rombo-pieno", "Installato"], daAggiornare: ["rombo-mezzo", "Da aggiornare"], assente: ["rombo-vuoto", "Non installato"] }[s.presenza];
        intitola(nome, programma.nome, marca, s.presenza === "assente");
        const aFuoco = fare.contains(document.activeElement);
        fare.replaceChildren(...bottoni(s, lavoro, lavora, installato).filter(Boolean));
        if (aFuoco) {
            fare.querySelector("button")?.focus({ preventScroll: true });
        }
    };

    function bottoni(s, lavoro, lavora, installato) {
        if (lavora) {
            return [lavoro.fase === "attesa" || lavoro.fase === "scarico" ? bottone("Annulla", fai("programma.annulla"), { tipo: "nudo" }) : null];
        }
        if (lavoro?.fase === "fallito") {
            return [bottone("Riprova", fai(`programma.${lavoro.cosa}`)), menu([
                ["Vai al sito", "fuori", fai("programma.sito")],
                ["Nascondi l'errore", "ferma", fai("programma.scorda")]])];
        }
        const sito = ["Vai al sito", "fuori", fai("programma.sito")];
        const guida = programma.guida && ["Come si prepara", "guida", fai("programma.guida")];
        if (s.presenza === "pagina") {
            return [bottone("Apri", fai("programma.apri"), { icona: "fuori" }), menu([sito])];
        }
        if (!installato) {
            return programma.installabile ? [bottone("Installa", fai("programma.installa")), menu([sito])]
                : [bottone(programma.negozio ? "Apri lo Store" : "Vai al sito", fai("programma.sito"), { icona: "fuori" }), guida && menu([guida])];
        }
        const togli = async () => await chiediConferma(`Disinstallare ${programma.nome}?`, programma.perdi ?? "Le sue impostazioni di solito restano. I giochi installati con lui potrebbero non partire più.", "Disinstalla")
            && prova("programma.togli", { id: programma.id });
        return [
            s.presenza === "daAggiornare" && bottone("Aggiorna", fai("programma.aggiorna"), { tipo: "oro" }),
            s.siApre && bottone("Apri", fai("programma.apri")),
            // Chi winget non riconosce si toglie da Windows: ACT, GShade, e tutto quello che si installa a mano
            menu([sito, guida, s.siToglie ? ["Disinstalla", "togli", togli] : ["Disinstalla da Windows", "togli", fai("programma.daWindows")]]),
        ];
    }

    nodo.aggiorna();
    return nodo;
}

/** Di chi non sta su winget, ma di cui si sa la versione, si dice anche quella. */
function racconta(programma, s) {
    if (programma.installabile || !s.ultima) {
        return programma.testo;
    }
    if (s.presenza === "assente") {
        return `${programma.testo} Adesso è alla ${s.ultima}.`;
    }
    return !s.versione ? programma.testo : piuVecchia(s.versione, s.ultima) ? `Hai la ${s.versione}, è uscita la ${s.ultima}: aprila e si aggiorna da sola.` : `Hai l'ultima, la ${s.versione}.`;
}

/** Numero per numero: la 11.0.9 viene prima della 11.0.10. */
function piuVecchia(mia, sua) {
    const [a, b] = [mia, sua].map(v => v.split(".").map(Number));
    const dove = b.findIndex((n, i) => n !== (a[i] ?? 0));
    return dove >= 0 && (a[dove] ?? 0) < b[dove];
}


/** Il driver della scheda video. Qui non si installa: si va dal programma di chi la fa, o dal suo sito. */
function rigaDriver() {
    const nome = el("p", { class: "nome" });
    const testo = el("p", { class: "testo" });
    const fare = el("div", { class: "fare" });
    const nodo = el("article", { class: "programma" }, figura(["icone/scheda.svg"]), el("div", null, nome, testo), fare);
    let firma = "";

    nodo.aggiorna = () => {
        const d = stato.driver;
        nodo.hidden = !d;
        if (!d) {
            return;
        }
        const suo = vociCatalogo().find(p => p.id === d.marca);
        const siApre = Boolean(stato.programmi.get(d.marca)?.siApre);
        const adesso = JSON.stringify([d, siApre]);
        if (adesso === firma) {
            return;
        }
        firma = adesso;
        const marca = d.vecchio ? ["rombo-mezzo", "Da aggiornare"] : d.ultimo && d.sicuro && d.installato ? ["rombo-pieno", "Aggiornato"] : null;
        intitola(nome, nomeDriver(d), marca);
        testo.textContent = comeSta(d);
        const sito = () => prova("driver.sito");
        const novita = d.novita && ["Cosa cambia", "novita", () => prova("driver.novita")];
        const aFuoco = fare.contains(document.activeElement);
        fare.replaceChildren(...(d.vecchio && siApre
            ? [bottone(`Apri ${suo.nome}`, () => prova("programma.apri", { id: d.marca }), { tipo: "oro" }), menu([["Scaricalo dal sito", "fuori", sito], novita])]
            : [bottone(d.vecchio ? "Scaricalo dal sito" : "Vai al sito", sito, { icona: "fuori", tipo: d.vecchio ? "oro" : "" }), novita && menu([novita])]).filter(Boolean));
        if (aFuoco) {
            fare.querySelector("button").focus({ preventScroll: true });
        }
    };

    nodo.aggiorna();
    return nodo;
}

export const nomeDriver = d => `Driver ${d.marca === "amd" ? "AMD" : "NVIDIA"}`;

/** Quello che si dice di un driver, in una riga. */
export function comeSta(d) {
    const hai = d.installato && `hai il ${d.installato}`;
    const uscito = d.quando ? `${d.ultimo} del ${data(d.quando)}` : d.ultimo;
    if (!d.ultimo) {
        return `${d.scheda}${hai ? `: ${hai}` : ""}. ${d.guaio ?? `Chiedo ${d.marca === "amd" ? "ad AMD" : "a NVIDIA"} qual è l'ultimo.`}`;
    }
    if (!d.sicuro) {
        return `${d.scheda}${hai ? `: ${hai}` : ""}. L'ultimo di AMD è il ${uscito}, ma questa scheda non è nel suo elenco: potrebbe non essere per lei.`;
    }
    if (!hai) {
        return `${d.scheda}: l'ultimo è il ${uscito}.`;
    }
    return `${d.scheda}: ${d.vecchio ? `${hai}, è uscito il ${uscito}` : d.installato === d.ultimo ? `hai l'ultimo, il ${uscito}` : `${hai}. L'ultimo pubblicato è il ${uscito}`}.`;
}

const righe = nodo => nodo.querySelectorAll(".programma").forEach(r => r.aggiorna());

function avvisoWinget(posto) {
    posto.replaceChildren(...[stato.guaio && nota("attenzione", stato.guaio, bottone("Riprova", async e => {
        e.target.disabled = true;
        await prova("programmi.controlla");
        e.target.disabled = false;
    }, { icona: "aggiorna" }))].filter(Boolean));
}

export function sezione(id) {
    const { titolo: nome, testo, gruppi } = stato.sezioni.find(s => s.id === id);
    const guaio = el("div");
    const corpo = el("div", null, gruppi.filter(g => g.programmi.length).map(g => el("section", { class: "gruppo" },
        el("h2", null, g.titolo), g.testo && el("p", null, g.testo), el("div", { class: "righe" }, g.driver && rigaDriver(), g.programmi.map(p => riga(p, id))))));
    const aggiorna = () => {
        avvisoWinget(guaio);
        righe(corpo);
    };
    aggiorna();
    return { nodo: el("div", { class: "dentro" }, titolo(nome, testo), id === "ia" && claude(), guaio, corpo), notizie: { programmi: aggiorna, lavoro: () => righe(corpo) } };
}

// --- Aggiornamenti ------------------------------------------------------------------------------------------------

export function aggiornamenti() {
    const guaio = el("div");
    const programmi = el("div", { class: "righe" });
    const giochiVecchi = el("div", { class: "righe" });
    const tutto = bottone("Aggiorna tutto", () => prova("programmi.aggiorna"), { tipo: "oro", icona: "aggiorna" });
    const controlla = bottone("Controlla adesso", async () => {
        controlla.disabled = true;
        await prova("programmi.controlla");
        controlla.disabled = false;
        if (!quantiVecchi() && !stato.guaio) {
            avvisa(stato.driver?.ultimo ? "Programmi e driver sono tutti aggiornati." : "I programmi sono tutti aggiornati.");
        }
    }, { icona: "aggiorna" });
    const riassunto = el("p");
    const daSoli = el("p", { class: "da-soli" });
    const parteProgrammi = el("section", { class: "gruppo" }, el("h2", null, "Programmi"), programmi);
    const parteDriver = el("section", { class: "gruppo" }, el("h2", null, "Scheda video"), el("div", { class: "righe" }, rigaDriver()));
    const parteGiochi = el("section", { class: "gruppo" }, el("h2", null, "Giochi"), el("p", null, "Li scarica Steam, quando il gioco è chiuso."), giochiVecchi);
    const visti = new Set();

    const metti = vivo(programmi, p => p.id, () => "", p => riga(p, p.sezione));
    const mettiGiochi = vivo(giochiVecchi, g => g.id, g => `${g.stato} ${Math.round((g.avanzamento ?? 0) * 100)}`, g => el("article", { class: "programma" },
        figura([...g.copertina, "icone/gioco.svg"]),
        el("div", null, el("p", { class: "nome" }, g.nome), el("p", { class: "testo" }, g.stato === "daAggiornare" ? "Un aggiornamento è in fila." : sottotitolo(g)),
            g.stato !== "daAggiornare" && barra(g.avanzamento ?? null)),
        el("div", { class: "fare" }, bottone("Vedi in Steam", () => prova("steam.scaricamenti"), { icona: "fuori" }))));

    function aggiorna() {
        avvisoWinget(guaio);
        // Quelli già aggiornati restano in pagina finché ci sei: sparire sotto il mouse confonde
        vecchi().forEach(p => visti.add(p.id));
        const elenco = vociCatalogo().filter(p => visti.has(p.id));
        const autonomi = vociCatalogo().filter(p => p.daSolo && stato.programmi.get(p.id)?.presenza === "presente").map(p => p.nome);
        const daFare = vecchi().filter(p => !inCorso(stato.programmi.get(p.id).lavoro));
        const inSteam = stato.giochi.giochi.filter(g => ["daAggiornare", "inArrivo", "inPausa"].includes(g.stato));
        metti(elenco);
        righe(programmi);
        righe(parteDriver);
        mettiGiochi(inSteam);
        parteDriver.hidden = !stato.driver;
        parteProgrammi.hidden = elenco.length === 0;
        parteGiochi.hidden = inSteam.length === 0;
        daSoli.hidden = autonomi.length === 0;
        daSoli.textContent = autonomi.length === 1 ? `${autonomi[0]} si aggiorna da solo, quindi qui non compare.` : `${elenca(autonomi)} si aggiornano da soli, quindi qui non compaiono.`;
        tutto.hidden = daFare.length < 2;
        const nuovi = daFare.length === 1 ? "Un programma ha una versione nuova" : `${daFare.length} programmi hanno una versione nuova`;
        riassunto.textContent = !stato.controllato ? "Chiedo a winget quali programmi hanno una versione nuova."
            : daFare.length ? `${nuovi}${stato.driver?.vecchio ? ", e la scheda video ha un driver nuovo" : ""}.`
                : stato.driver?.vecchio ? "La scheda video ha un driver nuovo."
                    : stato.guaio ? "" : inSteam.length ? "I programmi sono tutti aggiornati." : "È tutto aggiornato, programmi e giochi.";
    }

    aggiorna();
    return {
        nodo: el("div", { class: "dentro" }, el("header", { class: "titolo" }, el("h1", null, "Aggiornamenti"), riassunto, el("div", { class: "azioni" }, tutto, controlla)), guaio, parteProgrammi, parteDriver, parteGiochi, daSoli),
        notizie: { programmi: aggiorna, lavoro: aggiorna, giochi: aggiorna },
    };
}

// --- Impostazioni ----------------------------------------------------------------------------------------------------

function interruttore(nome, spiega, chiave) {
    const leva = el("button", { class: "interruttore", role: "switch", "aria-checked": String(stato.scelte[chiave]), "aria-label": nome, onclick: async () => {
        await scegli({ [chiave]: !stato.scelte[chiave] });
        leva.setAttribute("aria-checked", String(stato.scelte[chiave]));
    } });
    return el("div", { class: "regola" }, el("div", null, el("b", null, nome), el("p", null, spiega)), leva);
}

/** Come sopra, quando le possibilità sono più di due: [valore, come si chiama]. */
function bivio(nome, spiega, chiave, strade) {
    const segna = () => gruppo.querySelectorAll("button").forEach(b => b.setAttribute("aria-pressed", String(b.dataset.valore === stato.scelte[chiave])));
    const gruppo = el("div", { class: "scelta", role: "group", "aria-label": nome }, strade.map(([valore, testo]) =>
        el("button", { dati: { valore }, onclick: async () => { await scegli({ [chiave]: valore }); segna(); } }, testo)));
    segna();
    return el("div", { class: "regola" }, el("div", null, el("b", null, nome), el("p", null, spiega)), gruppo);
}

export function impostazioni() {
    const { pc } = stato;
    const pezzi = [pc.processore, pc.schedaVideo && `${pc.schedaVideo}${pc.driver ? `, driver ${pc.driver}` : ""}`, pc.memoria && `${pc.memoria} GB di RAM`, pc.windows].filter(Boolean);
    return {
        nodo: el("div", { class: "dentro" }, titolo("Impostazioni"), el("div", { class: "regole" },
            interruttore("Trailer in sottofondo", "Partono da soli, senza audio, dietro al gioco scelto. Consumano un po' di connessione.", "trailer"),
            interruttore("Fatti da parte quando gioco", "Quando parte un gioco la finestra si riduce a icona, e torna quando lo chiudi.", "riduci"),
            bivio("Quando mi riduci a icona", "In background sparisco dalla barra delle applicazioni e resto vicino all'orologio.", "riducendo",
                [["chiedi", "Chiedi"], ["sfondo", "In background"], ["normale", "Nella barra"]]),
            bivio("Quando mi chiudi", "In background le installazioni vanno avanti, e i giochi partono anche dalla mia icona.", "chiudendo",
                [["chiedi", "Chiedi"], ["sfondo", "In background"], ["normale", "Chiudi tutto"]]),
            interruttore("Avvisi dal background", "Con la finestra nascosta ti dico quando finisco di installare e, ogni sei ore, se c'è una versione nuova di un programma o del driver video.", "avvisi"),
            pezzi.length > 0 && el("div", { class: "regola" }, el("div", null, el("b", null, "Questo PC"), pezzi.map(p => el("p", null, p)))),
            el("div", { class: "regola" }, el("div", null, el("b", null, "Diario"), el("p", null, "Un file di testo con quello che è andato storto. Se qualcosa non funziona, dentro c'è il perché.")),
                bottone("Apri la cartella", () => prova("diario"), { icona: "cartella" })),
            el("div", { class: "regola" }, el("div", null, el("b", null, `Gaming Center ${stato.versione}, prototipo`),
                el("p", null, "Fatto da Neferion & Claude AI. Immagini, trailer e prezzi vengono da Steam, i programmi da winget."))))),
    };
}
