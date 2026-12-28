import { chiedi, quando } from "./ponte.js";
import { t } from "./lingua.js";
import { barra, bottone, el, segno } from "./pezzi.js";
import { avvisa, mettiProgrammi, quantiVecchi, stato, vai } from "./stato.js";
import { aggiornamenti, comeVa, gioco, giochi, impostazioni, inizio, quanto, scopri, sezione } from "./pagine.js";
import { screenshot } from "./screenshot.js";
import { saluta } from "./saluto.js";
import { apriRicerca } from "./ricerca.js";
import { conITasti, controller, metti, sopra } from "./frecce.js";

const pagina = document.getElementById("pagina");
const voci = document.getElementById("voci");
const cima = document.getElementById("cima");
const indietro = document.getElementById("indietro");

const VOCI = [
    ["inizio", t`Inizio`, "casa"], ["giochi", t`I tuoi giochi`, "giochi"], ["screenshot", t`Screenshot`, "screenshot"], ["scopri", t`Scopri`, "guida"], null,
    ["negozi", t`Negozi e launcher`, "negozi"], ["mod", t`Mod e addon`, "mod"], ["strumenti", t`Strumenti`, "strumenti"], ["emulatori", t`Emulatori`, "emulatori"], ["cloud", t`Cloud gaming`, "cloud"], null,
    ["ia", t`Assistenti IA`, "ai"], null,
    ["aggiornamenti", t`Aggiornamenti`, "aggiorna"], ["impostazioni", t`Impostazioni`, "scelte"],
];

// --- Da una pagina all'altra ------------------------------------------------------------------------

let adesso = null;
let postoDi = "";
let passi = history.state?.passo ?? 0;
const scorrimenti = new Map();

function apri() {
    const indirizzo = location.hash.replace(/^#\//, "") || "inizio";
    const [nome, dato] = indirizzo.split("/");
    if (postoDi) {
        scorrimenti.set(postoDi, pagina.scrollTop);
    }
    adesso?.chiudi?.();
    postoDi = indirizzo;
    adesso = { inizio, giochi, scopri, aggiornamenti, impostazioni, gioco: () => gioco(dato), screenshot: () => screenshot(dato) }[nome]?.() ?? sezione(nome);
    pagina.replaceChildren(adesso.nodo);
    pagina.scrollTop = scorrimenti.get(indirizzo) ?? 0;
    indietro.hidden = !dato;
    // Dalla scheda di un gioco resta accesa la voce da cui si è arrivati
    if (nome !== "gioco") {
        voci.querySelectorAll("button").forEach(b => b.dataset.id === nome ? b.setAttribute("aria-current", "page") : b.removeAttribute("aria-current"));
    }
    scorri();
    // Con i tasti o il controller si è già sul pulsante principale. Dalla barra a sinistra invece non ci si sposta
    if (conITasti() && !voci.contains(document.activeElement)) {
        metti([".gemma", ".griglia button", ".locandina", ".programma button", "button"].map(s => pagina.querySelector(s)).find(Boolean));
    }
}

const torna = () => passi > 0 ? history.back() : postoDi !== "inizio" && vai("inizio");

function scorri() {
    cima.classList.toggle("scorsa", pagina.scrollTop > 24);
}

const notizia = nome => adesso?.notizie?.[nome]?.();

// --- Barra a sinistra ----------------------------------------------------------------------------------

function disegnaVoci() {
    voci.replaceChildren(...VOCI.map(v => v ? el("button", { dati: { id: v[0] }, onclick: () => vai(v[0]) }, segno(v[2]), v[1]) : el("hr")));
}

function contaAggiornamenti() {
    const quanti = quantiVecchi();
    const voce = voci.querySelector("[data-id=aggiornamenti]");
    voce.querySelector(".conta")?.remove();
    if (quanti) {
        voce.append(el("span", { class: "conta", "aria-label": quanti === 1 ? t`1 aggiornamento` : t`${quanti} aggiornamenti` }, quanti));
    }
}

const pannello = document.getElementById("lavori");
const avanzamento = barra(null);
let mostrato = "";

/** In basso a sinistra, cosa sta succedendo adesso. */
function disegnaLavori() {
    const lavori = [...stato.programmi.values()].map(p => p.lavoro).filter(Boolean);
    const attivo = lavori.find(l => ["scarico", "installo", "tolgo"].includes(l.fase)) ?? lavori.find(l => l.fase === "attesa");
    if (!attivo) {
        mostrato = "";
        pannello.replaceChildren();
        return;
    }
    const inCoda = lavori.filter(l => l.fase === "attesa" && l !== attivo).length;
    const firma = `${attivo.id} ${inCoda}`;
    if (firma !== mostrato) {
        mostrato = firma;
        pannello.replaceChildren(el("p", null, attivo.nome), avanzamento, el("small", null, ""));
    }
    pannello.querySelector("small").textContent = [comeVa(attivo), inCoda && (inCoda === 1 ? t`Un altro in coda` : t`Altri ${inCoda} in coda`)].filter(Boolean).join(". ");
    avanzamento.metti(quanto(attivo));
}

// --- Notizie dal motore -----------------------------------------------------------------------------------

/** Una alla volta: se ne arrivano tante insieme si rilegge una volta sola. */
function conCalma(fai) {
    let lavora = false;
    let ancora = false;
    return async () => {
        if (lavora) {
            ancora = true;
            return;
        }
        lavora = true;
        do {
            ancora = false;
            await fai().catch(() => { });
        } while (ancora);
        lavora = false;
    };
}

const rileggi = {
    giochi: conCalma(async () => {
        stato.giochi = await chiedi("giochi");
        notizia("giochi");
    }),
    programmi: conCalma(async () => {
        mettiProgrammi(await chiedi("programmi"));
        contaAggiornamenti();
        disegnaLavori();
        notizia("programmi");
    }),
    driver: conCalma(async () => {
        stato.driver = await chiedi("driver") ?? null;
        // La NVIDIA App e AMD Software le versioni le sanno da qui
        mettiProgrammi(await chiedi("programmi"));
        contaAggiornamenti();
        notizia("programmi");
    }),
};

// Quello che cambia mentre la pagina si carica si rilegge dopo: altrimenti la prima risposta, già vecchia, coprirebbe quella nuova
let caricata = false;
const persi = new Set();
Object.keys(rileggi).forEach(nome => quando(nome, () => caricata ? rileggi[nome]() : persi.add(nome)));

quando("lavoro", lavoro => {
    const programma = stato.programmi.get(lavoro.id);
    if (!programma) {
        return;
    }
    const cambiaFase = programma.lavoro?.fase !== lavoro.fase;
    programma.lavoro = lavoro;
    disegnaLavori();
    notizia("lavoro");
    if (!cambiaFase) {
        return;
    }
    const fatto = { installa: t`${lavoro.nome} è installato.`, aggiorna: t`${lavoro.nome} è aggiornato.`, togli: t`${lavoro.nome} è stato disinstallato.` }[lavoro.cosa];
    if (lavoro.fase === "finito") {
        avvisa(lavoro.messaggio ? `${lavoro.nome}: ${lavoro.messaggio}` : fatto);
    } else if (lavoro.fase === "fallito") {
        avvisa(`${lavoro.nome}: ${lavoro.messaggio}`, { male: true });
    }
});

quando("acceso", id => {
    stato.acceso = id;
    stato.giochi.giochi.forEach(g => { g.acceso = g.id === id; });
    document.dispatchEvent(new Event("acceso"));
    notizia("acceso");
});

quando("nuova", versione => {
    stato.nuova = versione ?? null;
    contaAggiornamenti();
    notizia("programmi");
});

quando("domanda", saluta);
quando("vai", vai);

quando("finestra", ({ massimizzata }) => {
    const pulsante = document.querySelector("#finestra [data-cosa=ingrandisci]");
    const nome = massimizzata ? t`Ripristina` : t`Ingrandisci`;
    pulsante.title = nome;
    pulsante.setAttribute("aria-label", nome);
});

// --- Si comincia ---------------------------------------------------------------------------------------------

document.getElementById("finestra").addEventListener("click", e => {
    const cosa = e.target.closest("button")?.dataset.cosa;
    if (cosa) {
        chiedi("finestra", { cosa });
    }
});
document.getElementById("cerca").addEventListener("click", apriRicerca);
document.addEventListener("visibilitychange", () => document.hidden || notizia("tornata"));
indietro.addEventListener("click", torna);
pagina.addEventListener("scroll", scorri, { passive: true });
history.replaceState({ passo: passi }, "");
addEventListener("hashchange", () => {
    // Una pagina già vista ha il suo numero: così si sa sempre se dietro ce n'è un'altra
    passi = history.state?.passo ?? passi + 1;
    history.replaceState({ passo: passi }, "");
    apri();
});
addEventListener("keydown", e => {
    if ((e.ctrlKey && e.key.toLowerCase() === "k") || (e.key === "/" && !e.target.closest("input, select"))) {
        e.preventDefault();
        apriRicerca();
    } else if (e.key === "Escape" && !sopra() && !indietro.hidden) {
        torna();
    }
});
controller({
    indietro: () => {
        const aperta = sopra();
        aperta ? aperta.close() : torna();
    },
    cerca: apriRicerca,
    sezione: verso => {
        const nomi = VOCI.filter(Boolean).map(v => v[0]);
        const qui = nomi.indexOf(voci.querySelector("[aria-current]")?.dataset.id);
        vai(nomi[(qui + verso + nomi.length) % nomi.length]);
    },
});

try {
    const { giochi: raccolta, programmi, driver = null, nuova = null, sezioni, scelte, pc, versione } = await chiedi("avvio");
    Object.assign(stato, { giochi: raccolta, driver, nuova, sezioni, scelte, pc, versione, acceso: raccolta.giochi.find(g => g.acceso)?.id ?? 0 });
    mettiProgrammi(programmi);
    disegnaVoci();
    contaAggiornamenti();
    disegnaLavori();
    apri();
    caricata = true;
    persi.forEach(nome => rileggi[nome]());
} catch (errore) {
    pagina.replaceChildren(el("div", { class: "dentro vuoto-pagina" }, el("h1", null, t`Il Gaming Center non risponde`), el("p", null, errore.message),
        bottone(t`Riprova`, () => location.reload(), { icona: "aggiorna" })));
}
// Fin qui la finestra mostra solo il nostro segno
requestAnimationFrame(() => chiedi("finestra", { cosa: "pronta" }));
