// I trailer di Steam arrivano a pezzetti, in streaming HLS: hls.js li ricuce e sceglie la qualità giusta per la connessione.

import Hls from "./hls/hls.min.mjs";

/** da: da che secondo cominciare. I primi di solito sono loghi e classificazioni per età. */
export function suona(video, indirizzo, { muto = true, da = 0, guasto } = {}) {
    let hls = null;
    video.muted = muto;
    if (Hls.isSupported()) {
        hls = new Hls({
            enableWorker: false,
            startPosition: da,
            capLevelToPlayerSize: muto,
            abrEwmaDefaultEstimate: 8e6,
            maxBufferLength: 15,
            maxMaxBufferLength: 30,
            backBufferLength: 10,
        });
        hls.on(Hls.Events.ERROR, (_, errore) => {
            if (errore.fatal) {
                chiudi();
                guasto?.();
            }
        });
        hls.loadSource(indirizzo);
        hls.attachMedia(video);
    } else {
        video.src = indirizzo;
    }
    video.play().catch(() => { });

    function chiudi() {
        hls?.destroy();
        hls = null;
        video.pause();
        video.removeAttribute("src");
        video.load();
    }
    return { chiudi };
}
