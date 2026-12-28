// La chiacchierata con Claude dentro il Gaming Center.

import { chiedi, quando } from "./ponte.js";
import { t } from "./lingua.js";
import { bottone, el, figura, segno } from "./pezzi.js";
import { avvisa, chiediConferma, prova, vai } from "./stato.js";

const SPUNTI = [t`A cosa gioco stasera? Ho un'ora`, t`Cosa mi manca per giocare con gli amici?`, t`Quali giochi non apro da mesi e occupano tanto?`];

// La conversazione resta anche se si cambia pagina: finisce quando si chiude il programma o si ricomincia
const battute = [];
let risponde = false;
let chiave = false;
let pannello = null;

quando("ia", notizia => {
    const ultima = battute.at(-1);
    switch (notizia.tipo) {
        case "testo":
            ultima.guarda = "";
            ultima.testo += notizia.pezzo;
            break;
        case "guarda":
            ultima.guarda = notizia.testo;
            // Fra un giro e l'altro il testo riprende da capo riga
            ultima.testo += ultima.testo ? "\n\n" : "";
            break;
        case "pulsanti":
            ultima.pulsanti.push(...notizia.pulsanti);
            ultima.testo += ultima.testo ? "\n\n" : "";
            break;
        case "guaio":
            ultima.guaio = notizia.testo;
            break;
        case "fine":
            risponde = false;
            ultima.guarda = "";
            ultima.fermato = notizia.fermato;
            break;
    }
    pannello?.aggiorna();
});

/** Capoversi, elenchi e grassetti: il poco che Claude usa. Tutto il resto resta testo. */
function scrivi(testo) {
    const nodi = [];
    for (const pezzo of testo.trim().split(/\n{2,}/)) {
        const righe = pezzo.split("\n").filter(r => r.trim());
        const voci = righe.filter(r => /^\s*([-*•]|\d+\.)\s+/.test(r));
        const prima = righe.filter(r => !voci.includes(r));
        if (prima.length) {
            nodi.push(el("p", null, grassetti(prima.join(" "))));
        }
        if (voci.length) {
            nodi.push(el("ul", null, voci.map(v => el("li", null, grassetti(v.replace(/^\s*([-*•]|\d+\.)\s+/, ""))))));
        }
    }
    return nodi;
}

const grassetti = testo => testo.split(/\*\*(.+?)\*\*/).map((p, i) => i % 2 ? el("b", null, p) : p).filter(p => p !== "");

const AZIONI = {
    gioca: [nome => t`Gioca a ${nome}`, "avvia", id => prova("gioco.avvia", { id: Number(id) })],
    installa_gioco: [nome => t`Installa ${nome}`, "installa", id => prova("gioco.installa", { id: Number(id) })],
    scheda_gioco: [nome => t`Vedi ${nome}`, "giochi", id => vai(`gioco/${id}`)],
    installa_programma: [nome => t`Installa ${nome}`, "installa", id => prova("programma.installa", { id })],
    aggiorna_programma: [nome => t`Aggiorna ${nome}`, "aggiorna", id => prova("programma.aggiorna", { id })],
    apri_programma: [nome => t`Apri ${nome}`, "avvia", id => prova("programma.apri", { id })],
};

function battuta(b) {
    if (b.mia) {
        return el("div", { class: "battuta mia" }, el("p", null, b.testo));
    }
    return el("div", { class: "battuta" }, scrivi(b.testo),
        b.guarda && el("p", { class: "guarda" }, b.guarda),
        b.guaio && el("p", { class: "guaio" }, b.guaio),
        b.fermato && !b.testo && el("p", { class: "guarda" }, t`Interrotto.`),
        b.pulsanti.length > 0 && el("div", { class: "azioni" }, b.pulsanti.map(({ cosa, id, nome }) => {
            const [testo, icona, fai] = AZIONI[cosa];
            return bottone(testo(nome), () => fai(id), { icona });
        })));
}

export function claude() {
    const posto = el("section", { class: "claude", "aria-label": t`Chiedi a Claude` });

    function presentazione() {
        const campo = el("input", { type: "password", placeholder: "sk-ant-", "aria-label": t`Chiave API di Anthropic`, autocomplete: "off", spellcheck: "false" });
        const salva = el("button", { class: "bottone oro" }, t`Salva la chiave`);
        posto.replaceChildren(
            figura(["programma/claude?installato=no", "icone/ai.svg"], { alt: "" }),
            el("div", { class: "invito" },
                el("h2", null, t`Chiedi a Claude`),
                el("p", null, t`Vede i tuoi giochi e i programmi di questo PC. Ti consiglia a cosa giocare, trova quello che manca e ti prepara il pulsante: a premerlo sei sempre tu.`),
                el("p", null, t`Serve una chiave API di Anthropic. I piani Max, Ultra e Team includono crediti API ogni mese: si attivano su claude.ai, in Impostazioni, Fatturazione.`),
                el("form", { onsubmit: async e => {
                    e.preventDefault();
                    salva.disabled = true;
                    const messa = await prova("ia.chiave", { chiave: campo.value }) !== undefined;
                    salva.disabled = false;
                    if (messa) {
                        chiave = true;
                        disegna();
                        posto.querySelector("textarea").focus();
                    }
                } }, campo, salva, bottone(t`Crea una chiave`, () => prova("ia.console"), { tipo: "nudo", icona: "fuori", type: "button" })),
                el("p", { class: "piccolo" }, t`La chiave è salvata solo su questo PC, cifrata per il tuo utente di Windows. Ai server di Anthropic vanno le domande, gli elenchi dei tuoi giochi e programmi, il tuo Paese e com'è fatto il PC: processore, scheda video, driver, memoria e versione di Windows.`)));
    }

    function chiacchierata() {
        const elenco = el("div", { class: "battute", role: "log" });
        const campo = el("textarea", { rows: "1", placeholder: t`Chiedi a Claude`, "aria-label": t`Chiedi a Claude`, maxlength: "4000" });
        const manda = el("button", { class: "quadro", "aria-label": t`Invia`, title: t`Invia`, onclick: () => risponde ? prova("ia.ferma") : invia(campo.value) });
        const cima = el("header", null, el("h2", null, t`Chiedi a Claude`));
        const misura = () => {
            campo.style.height = "auto";
            campo.style.height = `${Math.min(campo.scrollHeight, 140)}px`;
        };

        async function invia(testo) {
            testo = testo.trim();
            if (!testo || risponde) {
                return;
            }
            campo.value = "";
            misura();
            battute.push({ mia: true, testo }, { testo: "", guarda: t`Ci penso`, pulsanti: [] });
            risponde = true;
            posto.aggiorna();
            try {
                await chiedi("ia.chiedi", { testo });
            } catch (errore) {
                risponde = false;
                Object.assign(battute.at(-1), { guarda: "", guaio: errore.message });
                posto.aggiorna();
            }
        }

        campo.addEventListener("input", misura);
        campo.addEventListener("keydown", e => {
            e.stopPropagation();
            if (e.key === "Enter" && !e.shiftKey) {
                e.preventDefault();
                invia(campo.value);
            }
        });

        posto.aggiorna = () => {
            const inFondo = elenco.scrollHeight - elenco.scrollTop - elenco.clientHeight < 60;
            elenco.replaceChildren(...(battute.length ? battute.map(battuta)
                : [el("p", { class: "guarda" }, t`Vede i tuoi giochi e i programmi di questo PC. Prova con una di queste:`),
                    el("div", { class: "azioni" }, SPUNTI.map(s => bottone(s, () => invia(s))))]));
            manda.replaceChildren(segno(risponde ? "ferma" : "manda"));
            manda.title = risponde ? t`Ferma` : t`Invia`;
            manda.setAttribute("aria-label", manda.title);
            cima.replaceChildren(el("h2", null, t`Chiedi a Claude`),
                battute.length > 0 && !risponde ? bottone(t`Nuova conversazione`, async () => {
                    await prova("ia.ricomincia");
                    battute.length = 0;
                    posto.aggiorna();
                    campo.focus();
                }, { tipo: "nudo" }) : "",
                bottone(t`Rimuovi la chiave`, async () => {
                    if (await chiediConferma(t`Rimuovere la chiave?`, t`La tolgo da questo PC. Su Anthropic resta valida finché non la cancelli da lì.`, t`Rimuovi`)) {
                        await prova("ia.scorda");
                        battute.length = 0;
                        chiave = false;
                        disegna();
                    }
                }, { tipo: "nudo" }));
            if (inFondo || battute.at(-2)?.mia && !battute.at(-1).testo) {
                elenco.scrollTop = elenco.scrollHeight;
            }
        };
        posto.replaceChildren(cima, elenco, el("div", { class: "scrivi" }, campo, manda));
        posto.aggiorna();
    }

    const disegna = () => {
        posto.classList.toggle("senza-chiave", !chiave);
        posto.aggiorna = () => { };
        chiave ? chiacchierata() : presentazione();
    };

    chiedi("ia").then(s => {
        chiave = s.chiave;
        disegna();
    }).catch(errore => avvisa(errore.message, { male: true }));
    pannello = posto;
    posto.aggiorna = () => { };
    return posto;
}
