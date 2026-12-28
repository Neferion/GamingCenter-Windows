// Le frasi della finestra sono scritte in italiano, dentro t`…`. Quando la lingua è l'inglese il motore manda il dizionario.

import { chiedi } from "./ponte.js";

const { codice, luogo, parole } = await chiedi("lingua").catch(() => ({ codice: "it", luogo: "it-IT" }));

/** codice: it o en. luogo: come si scrivono date e numeri. */
export { codice, luogo };

function traduci(frase) {
    if (codice === "it") {
        return frase;
    }
    if (parole[frase] === undefined) {
        console.error(`Manca in inglese: ${frase}`);
    }
    return parole[frase] ?? frase;
}

// Dal 8 dicembre, il 11 marzo: davanti a otto e undici l'articolo si apostrofa
const accorda = frase => frase.replace(/\b([Dd]el|[Aa]l|[Dd]al|[Ii]l) (?=(8|11) \p{L})/gu, (_, prima) => /il$/i.test(prima) ? `${prima[0] === "I" ? "L" : "l"}'` : `${prima}l'`);

/** t`Scarico ${a} di ${b} MB` si cerca come «Scarico {0} di {1} MB»: in inglese i pezzi possono cambiare posto. */
export function t(pezzi, ...valori) {
    const modello = pezzi.reduce((tutto, pezzo, i) => `${tutto}{${i - 1}}${pezzo}`);
    const frase = traduci(modello).replace(/\{(\d)\}/g, (_, quale) => valori[quale]);
    return codice === "it" && valori.length ? accorda(frase) : frase;
}

// Quello che è già scritto in index.html
document.documentElement.lang = codice;
for (const nodo of document.querySelectorAll("[data-t]")) {
    for (const nome of ["aria-label", "title"].filter(n => nodo.hasAttribute(n))) {
        nodo.setAttribute(nome, traduci(nodo.getAttribute(nome)));
    }
    if (!nodo.children.length && nodo.textContent) {
        nodo.textContent = traduci(nodo.textContent);
    }
}
