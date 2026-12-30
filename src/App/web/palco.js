// Il palco: il gioco scelto riempie lo sfondo, e dopo un attimo parte il suo trailer.

import { t } from "./lingua.js";
import { barra, bottone, el, figura, gemma, maiuscola, menu, ore, quandoFu, quandoSara, segno } from "./pezzi.js";
import { calma, chiediConferma, prova, stato, vai } from "./stato.js";
import { suona } from "./video.js";
import { apriCinema, cinemaAperto } from "./cinema.js";

const ATTESA = 1300;

/** Una riga su un gioco, detta come la direbbe una persona. */
export function frase(gioco) {
    const giocato = gioco.minuti > 0 && t`${ore(gioco.minuti)} di gioco`;
    const ultima = gioco.ultima > 0 && t`l'ultima volta ${quandoFu(gioco.ultima)}`;
    const storia = giocato || ultima ? `${maiuscola([giocato, ultima].filter(Boolean).join(", "))}.` : "";
    const insieme = (...frasi) => frasi.filter(Boolean).join(" ");
    if (stato.acceso === gioco.id) {
        return insieme(t`È aperto adesso.`, storia);
    }
    switch (gioco.stato) {
        case "inArrivo":
            return t`Steam lo sta scaricando.`;
        case "inPausa":
            return t`Il download è in pausa.`;
        case "inCoda":
            return gioco.turno === "programmato" ? t`Steam lo scarica ${quandoSara(gioco.quando)}.`
                : gioco.turno === "inCoda" ? t`Il download è in coda su Steam.`
                    : stato.giochi.steamAperto ? t`Il download non è finito. Fallo ripartire dai download di Steam.` : t`Il download non è finito. Steam lo continua quando lo apri.`;
        case "daAggiornare":
            return insieme(t`C'è un aggiornamento: Steam lo scarica prima di farti giocare.`, storia);
        case "assente":
            return storia ? insieme(storia, t`Ora non è installato.`) : t`È nella tua libreria, ma non su questo PC.`;
        default:
            return storia || t`È pronto, ma non l'hai ancora aperto.`;
    }
}

export async function gioca(gioco) {
    await prova("gioco.avvia", { id: gioco.id });
}

function principale(gioco) {
    switch (gioco.stato) {
        case "inArrivo":
        case "inPausa":
        case "inCoda":
            return gemma(t`Vedi il download`, () => prova("steam.scaricamenti"), { icona: "installa" });
        case "assente":
            return gemma(t`Installa`, () => prova("gioco.installa", { id: gioco.id }), { icona: "installa" });
        default:
            return stato.acceso === gioco.id
                ? gemma(t`In gioco`, () => { }, { disabled: true })
                : gemma(t`Gioca`, () => gioca(gioco));
    }
}

export function altreAzioni(gioco) {
    const sulDisco = gioco.stato !== "assente";
    return menu([
        [t`Pagina su Steam`, "fuori", () => prova("gioco.negozio", { id: gioco.id })],
        sulDisco && [t`Cartella del gioco`, "cartella", () => prova("gioco.cartella", { id: gioco.id })],
        sulDisco && [t`Disinstalla`, "togli", async () => {
            if (await chiediConferma(t`Disinstallare ${gioco.nome}?`, t`Se ne occupa Steam, che ti chiederà conferma. Il gioco resta nella tua libreria.`, t`Vai a Steam`)) {
                prova("gioco.togli", { id: gioco.id });
            }
        }],
    ], { classe: "bottone" });
}

export class Palco {
    #firma = "";
    #immagine = "";
    #trailer = null;
    #lettore = null;
    #video = null;
    #orologio = 0;
    #finito = false;
    #muto = true;
    #visibile = true;
    #occhio;
    #decidi = () => this.#valuta();

    constructor({ intero = false } = {}) {
        this.intero = intero;
        this.scena = el("div", { class: "scena" });
        this.detto = el("div", { class: "detto" });
        this.audio = el("button", { class: "tondo audio", hidden: true, onclick: () => this.#cambiaAudio() });
        this.nodo = el("section", { class: `palco${intero ? " intero" : ""}`, "aria-live": "off" }, this.scena, this.detto, this.audio);
        // Possono arrivarne più d'una insieme, dalla più vecchia: vale l'ultima
        this.#occhio = new IntersectionObserver(voci => {
            this.#visibile = voci.at(-1).intersectionRatio > 0.4;
            this.#valuta();
        }, { threshold: [0, 0.4, 0.8] });
        this.#occhio.observe(this.nodo);
        document.addEventListener("visibilitychange", this.#decidi);
        document.addEventListener("cinema", this.#decidi);
        document.addEventListener("scelte", this.#decidi);
        document.addEventListener("acceso", this.#decidi);
        // Le animazioni di Windows si possono accendere e spegnere mentre la finestra è aperta
        calma.addEventListener("change", this.#decidi);
    }

    /** Un gioco della libreria. Si può richiamare quando cambia qualcosa: rifà solo quello che è diverso. */
    mostra(gioco) {
        this.#sfondo(gioco.sfondo, gioco.trailer);
        this.#racconta(gioco.nome, gioco.logo, [gioco.stato, gioco.turno, gioco.quando, gioco.avanzamento, gioco.minuti, gioco.ultima, stato.acceso === gioco.id, stato.giochi.steamAperto].join(), () => [
            el("p", { class: "frase" }, frase(gioco)),
            gioco.stato === "inArrivo" ? barra(null) : gioco.avanzamento > 0 && barra(gioco.avanzamento),
            el("div", { class: "azioni" },
                principale(gioco),
                gioco.trailer && bottone(t`Trailer`, () => apriCinema(gioco.id, 0), { icona: "avvia" }),
                this.intero ? altreAzioni(gioco) : bottone(t`Dettagli`, () => vai(`gioco/${gioco.id}`))),
        ]);
    }

    /** Un gioco del negozio che non è nella libreria. */
    mostraArticolo(articolo, logo) {
        this.#sfondo([articolo.sfondo ?? articolo.manifesto ?? articolo.testata], articolo.trailer[0]?.video);
        this.#racconta(articolo.nome, logo, "", () => [
            articolo.descrizione && !this.intero && el("p", { class: "frase" }, articolo.descrizione),
            el("div", { class: "azioni" },
                gemma(articolo.gratis && !articolo.atteso ? t`Installa` : t`Vedi su Steam`,
                    () => prova(articolo.gratis && !articolo.atteso && stato.giochi.ceSteam ? "gioco.installa" : "gioco.negozio", { id: articolo.id }),
                    { icona: articolo.gratis && !articolo.atteso ? "installa" : "fuori" }),
                articolo.trailer.length > 0 && bottone(t`Trailer`, () => apriCinema(articolo.id, 0), { icona: "avvia" })),
        ]);
    }

    /** Solo parole, sullo sfondo di casa. La firma cambia quando i pulsanti vanno rifatti. */
    mostraMessaggio(titolo, testo, azioni, firma = "") {
        this.#sfondo(["immagini/tramonto.webp"], null);
        this.#racconta(titolo, [], `${testo} ${firma}`, () => [el("p", { class: "frase" }, testo), el("div", { class: "azioni" }, azioni())]);
    }

    distruggi() {
        this.#smetti();
        this.#occhio.disconnect();
        for (const evento of ["visibilitychange", "cinema", "scelte", "acceso"]) {
            document.removeEventListener(evento, this.#decidi);
        }
        calma.removeEventListener("change", this.#decidi);
    }

    // --- Dentro ---

    #racconta(nome, logo, firma, resto) {
        firma = `${nome} ${logo} ${firma}`;
        if (firma === this.#firma) {
            return;
        }
        this.#firma = firma;
        const aFuoco = this.detto.contains(document.activeElement);
        const titolo = el("h1", null, nome);
        const testa = logo.length
            ? figura(logo, { alt: nome, subito: true, riserva: () => titolo })
            : titolo;
        if (testa !== titolo) {
            testa.className = "logo";
        }
        this.detto.replaceChildren(...[testa, ...resto()].filter(Boolean));
        if (aFuoco) {
            this.detto.querySelector("button:not([disabled])")?.focus({ preventScroll: true });
        }
    }

    #sfondo(immagini, trailer) {
        const chiave = immagini.join();
        if (chiave !== this.#immagine) {
            this.#immagine = chiave;
            const vecchie = [...this.scena.querySelectorAll("img")];
            const via = () => vecchie.forEach(v => {
                v.classList.remove("acceso");
                setTimeout(() => v.remove(), 700);
            });
            const nuova = figura([...immagini, "immagini/tramonto.webp"], {
                subito: true,
                pronta: img => {
                    img.classList.add("acceso");
                    via();
                },
            });
            this.scena.prepend(nuova);
        }
        if (trailer !== this.#trailer) {
            this.#smetti();
            this.#trailer = trailer ?? null;
            this.#finito = false;
            this.#valuta();
        }
    }

    #valuta() {
        const si = this.#trailer && !this.#finito && stato.scelte.trailer && !calma.matches && this.#visibile
            && !document.hidden && !stato.acceso && !cinemaAperto();
        clearTimeout(this.#orologio);
        if (this.#lettore) {
            this.#lettore.muovi(si);
        } else if (si) {
            this.#orologio = setTimeout(() => this.#comincia(), ATTESA);
        }
    }

    #comincia() {
        const video = el("video", { playsinline: true, disablepictureinpicture: true });
        this.#video = video;
        video.volume = stato.scelte.volume / 100;
        video.addEventListener("playing", () => {
            video.classList.add("acceso");
            this.audio.hidden = false;
            this.#segnaAudio();
        });
        video.addEventListener("ended", () => {
            this.#finito = true;
            this.#smetti();
        });
        this.scena.append(video);
        this.#lettore = suona(video, this.#trailer, { muto: this.#muto, da: 6, prove: 3, guasto: () => { this.#finito = true; this.#smetti(); } });
    }

    #smetti() {
        clearTimeout(this.#orologio);
        const video = this.#video;
        const lettore = this.#lettore;
        this.#video = this.#lettore = null;
        this.audio.hidden = true;
        if (video) {
            video.classList.remove("acceso");
            // Prima svanisce, poi si spegne
            setTimeout(() => {
                lettore?.chiudi();
                video.remove();
            }, 600);
        }
    }

    #cambiaAudio() {
        this.#muto = !this.#muto;
        if (this.#video) {
            this.#video.muted = this.#muto;
        }
        this.#segnaAudio();
    }

    #segnaAudio() {
        const nome = this.#muto ? t`Attiva l'audio` : t`Disattiva l'audio`;
        this.audio.replaceChildren(segno(this.#muto ? "muto" : "audio"));
        this.audio.title = nome;
        this.audio.setAttribute("aria-label", nome);
    }
}
