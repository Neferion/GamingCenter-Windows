// Il filo con il motore: una domanda e la sua risposta, e ogni tanto una notizia.

const web = window.chrome.webview;
const attese = new Map();
const ascolti = new Map();
let numero = 0;

web.addEventListener("message", ({ data }) => {
    if (data.ev) {
        ascolti.get(data.ev)?.forEach(fai => fai(data.d));
        return;
    }
    const attesa = attese.get(data.n);
    attese.delete(data.n);
    if (data.ok) {
        attesa?.bene(data.d);
    } else {
        attesa?.male(new Error(data.e));
    }
});

export function chiedi(comando, dati) {
    return new Promise((bene, male) => {
        attese.set(++numero, { bene, male });
        web.postMessage({ n: numero, c: comando, d: dati });
    });
}

export function quando(evento, fai) {
    if (!ascolti.has(evento)) {
        ascolti.set(evento, new Set());
    }
    ascolti.get(evento).add(fai);
}
