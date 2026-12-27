// La finestra si sta riducendo o chiudendo: il programma resta in background, o no?

import { chiedi } from "./ponte.js";
import { el } from "./pezzi.js";
import { elenca, scegli, stato } from "./stato.js";

const finestra = document.getElementById("saluto");

const DOMANDE = {
    riduci: {
        scelta: "riducendo",
        titolo: "Resto in background?",
        strade: [
            ["sfondo", "Sì, vicino all'orologio", "Sparisco dalla barra delle applicazioni e resto attivo. Un clic sulla mia icona e torno."],
            ["barra", "No, riduci e basta", "Vado nella barra delle applicazioni, come le altre finestre. Resto attivo anche lì."],
        ],
    },
    chiudi: {
        scelta: "chiudendo",
        titolo: "Chiudo tutto o resto in background?",
        strade: [
            ["sfondo", "Resta in background", "Sto vicino all'orologio. Le installazioni vanno avanti, e ti avviso quando finiscono o quando esce una versione nuova."],
            ["spegni", "Chiudi tutto", "Non resta acceso niente."],
        ],
    },
};

/** Arriva dalla finestra. La risposta torna a lei; «resta» vuol dire che la persona ci ha ripensato. */
export function saluta({ cosa, lavori }) {
    const { scelta, titolo, strade } = DOMANDE[cosa];
    const ricorda = el("input", { type: "checkbox" });
    // Chi ha già scelto di chiudere sempre arriva qui solo perché c'è un'installazione a metà: la sua scelta non si tocca
    const daRicordare = stato.scelte[scelta] === "chiedi";
    const aMeta = lavori.length ? `Sto lavorando a ${elenca(lavori)}: se chiudi adesso, si ferma a metà.` : "";
    finestra.onclose = null;
    finestra.close();
    finestra.returnValue = "";
    finestra.replaceChildren(el("form", { method: "dialog" },
        el("h2", { id: "saluto-titolo" }, titolo),
        strade.map(([strada, nome, spiega]) => el("button", { class: "strada", value: strada },
            el("b", null, nome), el("span", { class: strada === "spegni" && aMeta ? "male" : null }, strada === "spegni" && aMeta || spiega))),
        el("div", { class: "azioni" },
            daRicordare && el("label", null, ricorda, "Ricorda la scelta. Si cambia dalle Impostazioni"),
            el("button", { class: "bottone nudo", value: "resta" }, "Annulla"))));
    finestra.onclose = async () => {
        if (finestra.open) {
            // Si era chiusa quella di prima, e questa ha preso il suo posto
            return;
        }
        // Con Esc non risponde nessuno
        const strada = finestra.returnValue || "resta";
        if (ricorda.checked && strada !== "resta") {
            await scegli({ [scelta]: strada === "sfondo" ? "sfondo" : "normale" });
        }
        chiedi("finestra", { cosa: strada }).catch(() => { });
    };
    finestra.showModal();
    finestra.querySelector(".strada").focus();
}

// Se intanto la finestra se n'è andata per conto suo, per esempio perché è partito un gioco, la domanda non serve più
document.addEventListener("visibilitychange", () => document.hidden && finestra.open && finestra.close("resta"));
