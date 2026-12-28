// Una ricerca sola per tutto: i tuoi giochi, i programmi del catalogo e il negozio di Steam.

import { chiedi } from "./ponte.js";
import { t } from "./lingua.js";
import { el, figura, quandoFu, segno } from "./pezzi.js";
import { stato, vai, vociCatalogo } from "./stato.js";
import { comeSta, icona, nomeDriver } from "./pagine.js";

const finestra = document.getElementById("ricerca");

/** Minuscole, senza accenti e senza segni, come fa il motore. */
const semplice = testo => testo.normalize("NFD").replace(/[\u0300-\u036f'’™®©]/g, "").toLowerCase().replace(/[^\p{L}\p{N}]+/gu, " ").trim();

export function apriRicerca() {
    if (finestra.open || document.querySelector("dialog[open]")) {
        return;
    }
    const campo = el("input", { type: "text", placeholder: t`Un gioco, un negozio o un programma`, "aria-label": t`Cosa cerchi`, spellcheck: "false", autocomplete: "off" });
    const esiti = el("div", { class: "esiti", role: "listbox" });
    finestra.replaceChildren(el("label", null, segno("cerca"), campo), esiti);
    let giro = 0;
    let attesa = 0;
    let scelto = 0;

    const voci = () => [...esiti.querySelectorAll(".esito")];
    const evidenzia = nuovo => {
        const tutte = voci();
        scelto = tutte.length ? (nuovo + tutte.length) % tutte.length : 0;
        tutte.forEach((v, i) => v.setAttribute("aria-selected", String(i === scelto)));
        tutte[scelto]?.scrollIntoView({ block: "nearest" });
    };
    const esito = (dove, immagine, nome, sotto) => el("button", { class: "esito", role: "option", tabindex: "-1", onclick: () => { finestra.close(); vai(dove); } },
        immagine, el("span", null, el("b", null, nome), sotto && el("small", null, sotto)));

    async function cerca() {
        const mio = ++giro;
        const parole = semplice(campo.value).split(" ").filter(Boolean);
        clearTimeout(attesa);
        if (!parole.length) {
            const recenti = stato.giochi.giochi.filter(g => g.stato !== "assente").slice(0, 5);
            esiti.replaceChildren(...(recenti.length ? [el("h3", null, t`Giocati di recente`), ...recenti.map(delGioco)]
                : [el("p", { class: "niente" }, t`Prova con «fortnite» o «emulatore ps2».`)]));
            evidenzia(0);
            return;
        }
        const trovati = stato.giochi.giochi.filter(g => {
            const nome = ` ${semplice(g.nome)}`;
            return parole.every(p => nome.includes(` ${p}`)) || nome.replaceAll(" ", "").includes(parole.join(""));
        }).slice(0, 5);
        const programmi = await chiedi("programmi.cerca", { testo: campo.value }).catch(() => []);
        if (mio !== giro) {
            return;
        }
        const catalogo = new Map(vociCatalogo().map(p => [p.id, p]));
        const pezzi = [];
        if (trovati.length) {
            pezzi.push(el("h3", null, t`I tuoi giochi`), ...trovati.map(delGioco));
        }
        // Il driver non è un programma del catalogo, ma chi lo cerca vuole sapere se è vecchio
        const driver = stato.driver && parole.every(p => ` driver aggiorna aggiornare aggiornamento update scheda video graphics card gpu ${semplice(stato.driver.scheda)} ${stato.driver.marca}`.includes(` ${p}`))
            && parole.some(p => p.length > 2 && "driver".startsWith(p));
        if (driver || programmi.length) {
            pezzi.push(el("h3", null, t`Programmi`), driver && esito("aggiornamenti", figura(["icone/scheda.svg"]), nomeDriver(stato.driver), comeSta(stato.driver)),
                ...programmi.slice(0, 6).map(id => catalogo.get(id)).filter(Boolean).map(p => esito(p.sezione, icona(p, p.sezione), p.nome, p.testo)));
        }
        const negozio = el("div");
        negozio.append(el("p", { class: "niente" }, t`Cerco anche su Steam.`));
        esiti.replaceChildren(...pezzi.filter(Boolean), negozio);
        evidenzia(0);
        attesa = setTimeout(async () => {
            let arrivati = [];
            let guaio = "";
            try {
                arrivati = await chiedi("scopri.cerca", { testo: campo.value });
            } catch (errore) {
                guaio = errore.message;
            }
            if (mio !== giro) {
                return;
            }
            const nuovi = arrivati.filter(a => !trovati.some(g => g.id === a.id)).slice(0, 6);
            negozio.replaceChildren(...(nuovi.length ? [el("h3", null, t`Su Steam`), ...nuovi.map(a =>
                esito(`gioco/${a.id}`, el("img", { class: "larga", src: a.manifesto, alt: "" }), a.nome, a.gratis ? t`Gratis` : a.prezzo?.testo))]
                : guaio ? [el("p", { class: "niente" }, guaio)]
                    : pezzi.length ? [] : [el("p", { class: "niente" }, t`Non trovo niente per «${campo.value.trim()}».`)]));
            evidenzia(scelto);
        }, 280);
    }

    const delGioco = g => esito(`gioco/${g.id}`, figura([...g.copertina, "icone/gioco.svg"]), g.nome,
        g.stato === "assente" ? t`Non installato` : g.ultima ? t`Giocato ${quandoFu(g.ultima)}` : t`Installato`);

    campo.addEventListener("input", cerca);
    finestra.onkeydown = e => {
        if (e.key === "ArrowDown" || e.key === "ArrowUp") {
            e.preventDefault();
            evidenzia(scelto + (e.key === "ArrowDown" ? 1 : -1));
        } else if (e.key === "Enter") {
            e.preventDefault();
            voci()[scelto]?.click();
        }
        e.stopPropagation();
    };
    finestra.onclick = e => e.target === finestra && finestra.close();
    finestra.onclose = () => {
        giro++;
        clearTimeout(attesa);
    };
    finestra.showModal();
    campo.focus();
    cerca();
}
