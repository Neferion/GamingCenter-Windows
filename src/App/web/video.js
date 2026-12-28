// I trailer di Steam arrivano a pezzetti, in streaming HLS: hls.js li ricuce e sceglie la qualità giusta per la connessione.

import Hls from "./hls/hls.min.mjs";

/**
 * da: da che secondo cominciare. I primi di solito sono loghi e classificazioni per età.
 * prove: quante volte riprendere se la rete inciampa, aspettando ogni volta un po' di più. Poi ci si arrende.
 */
export function suona(video, indirizzo, { muto = true, da = 0, prove = 1, guasto } = {}) {
    let hls = null;
    let orologio = 0;
    let fatte = 0;
    let va = true;
    video.muted = muto;
    if (Hls.isSupported()) {
        comincia(da);
    } else {
        video.src = indirizzo;
        muovi(true);
    }

    /** Chi lo ferma mentre si aspetta la rete lo ritrova fermo. */
    function muovi(si) {
        va = si;
        if (va) {
            video.play().catch(() => { });
        } else {
            video.pause();
        }
    }

    function comincia(punto) {
        hls = new Hls({
            enableWorker: false,
            startPosition: punto,
            capLevelToPlayerSize: muto,
            abrEwmaDefaultEstimate: 8e6,
            maxBufferLength: 15,
            maxMaxBufferLength: 30,
            backBufferLength: 10,
        });
        hls.on(Hls.Events.ERROR, (_, errore) => {
            if (!errore.fatal) {
                return;
            }
            const dovera = Math.max(punto, video.currentTime);
            hls.destroy();
            hls = null;
            if (fatte < prove) {
                fatte++;
                orologio = setTimeout(() => comincia(dovera), 2000 * fatte);
            } else {
                chiudi();
                guasto?.();
            }
        });
        hls.loadSource(indirizzo);
        hls.attachMedia(video);
        muovi(va);
    }

    function chiudi() {
        clearTimeout(orologio);
        hls?.destroy();
        hls = null;
        video.pause();
        video.removeAttribute("src");
        video.load();
    }
    return { chiudi, muovi };
}
