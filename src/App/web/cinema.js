// Trailer e immagini a tutta finestra.

import { chiedi } from "./ponte.js";
import { t } from "./lingua.js";
import { bottone, el } from "./pezzi.js";
import { avvisa, stato } from "./stato.js";
import { suona } from "./video.js";

const finestra = document.getElementById("cinema");
let lettore = null;

export const cinemaAperto = () => finestra.open;

/** I pezzi da guardare di un gioco: prima i trailer, poi le immagini. */
export const pellicola = articolo => [
    ...articolo.trailer.map(({ video, fermo, nome }) => ({ video, fermo, nome })),
    ...articolo.foto.map((f, i) => ({ foto: f.grande, piccola: f.piccola, nome: t`Immagine ${i + 1}` })),
];

export async function apriCinema(id, quale) {
    try {
        const { articolo } = await chiedi("gioco.scheda", { id });
        const pezzi = articolo ? pellicola(articolo) : [];
        if (!pezzi.length) {
            throw new Error(t`Su Steam questo gioco non ha né trailer né immagini.`);
        }
        guarda(articolo.nome, pezzi, quale);
    } catch (errore) {
        avvisa(errore.message, { male: true });
    }
}

/** Pezzi: { video o foto, nome }, più piccola da far vedere mentre arriva quella grande, e mostra se il file è della persona. */
export function guarda(gioco, pezzi, quale) {
    const schermo = el("div", { class: "schermo" });
    const nome = el("p");
    const posto = el("small");
    const gira = di => metti((quale + di + pezzi.length) % pezzi.length);
    const prima = bottone("", () => gira(-1), { tipo: "nudo", icona: "indietro", "aria-label": t`Precedente`, title: t`Precedente` });
    const dopo = bottone("", () => gira(1), { tipo: "nudo", icona: "avanti", "aria-label": t`Successivo`, title: t`Successivo` });
    prima.hidden = dopo.hidden = pezzi.length < 2;
    finestra.replaceChildren(schermo, el("div", { class: "piede" }, nome, posto, prima, dopo,
        pezzi[quale].mostra && bottone(t`Mostra nella cartella`, () => pezzi[quale].mostra(), { icona: "cartella" }),
        bottone(t`Chiudi`, () => finestra.close(), { icona: "ferma" })));

    function metti(nuovo) {
        quale = nuovo;
        lettore?.chiudi();
        lettore = null;
        const pezzo = pezzi[quale];
        nome.textContent = `${gioco}: ${pezzo.nome}`;
        posto.textContent = t`${quale + 1} di ${pezzi.length}`;
        if (pezzo.video) {
            const video = el("video", { controls: true, playsinline: true, controlslist: "nodownload noremoteplayback", poster: pezzo.fermo });
            video.volume = stato.scelte.volume / 100;
            video.addEventListener("volumechange", () => {
                clearTimeout(video.ricorda);
                video.ricorda = setTimeout(() => {
                    stato.scelte.volume = Math.round(video.volume * 100);
                    chiedi("scelte", { volume: stato.scelte.volume }).catch(() => { });
                }, 600);
            });
            video.addEventListener("ended", () => pezzi[quale + 1]?.video && gira(1));
            schermo.replaceChildren(video);
            lettore = suona(video, pezzo.video, { muto: false, guasto: () => avvisa(t`Questo trailer non parte. Prova con il prossimo.`, { male: true }) });
            video.focus();
        } else {
            const intera = el("img", { src: pezzo.foto, alt: `${pezzo.nome}, ${gioco}` });
            intera.addEventListener("error", () => intera.remove());
            schermo.replaceChildren(...[pezzo.piccola && el("img", { src: pezzo.piccola, alt: "" }), intera].filter(Boolean));
            // La prossima si prepara, così scorrendo non si aspetta
            new Image().src = pezzi[(quale + 1) % pezzi.length].foto ?? "";
            dopo.focus();
        }
    }

    finestra.onkeydown = e => {
        const inVideo = e.target.tagName === "VIDEO";
        // Dentro un video le frecce spostano il tempo; con Maiusc si cambia pezzo anche lì
        if ((e.key === "ArrowRight" || e.key === "ArrowLeft") && (!inVideo || e.shiftKey)) {
            e.preventDefault();
            e.stopPropagation();
            gira(e.key === "ArrowRight" ? 1 : -1);
        }
    };
    finestra.onclose = () => {
        lettore?.chiudi();
        lettore = null;
        finestra.replaceChildren();
        document.dispatchEvent(new Event("cinema"));
    };
    finestra.showModal();
    document.dispatchEvent(new Event("cinema"));
    metti(Math.min(quale, pezzi.length - 1));
}
