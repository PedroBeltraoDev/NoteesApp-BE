const SESSION_KEY = 'noteesapp_blazor_session';

// localStorage pode falhar (modo privado, cota): aí a sessão fica só na memória, até recarregar a página
let memory = null;
let useMemory = false;

export function readSession() {
    if (useMemory) return memory;
    try { return localStorage.getItem(SESSION_KEY); } catch { return null; }
}

export function writeSession(json) {
    try {
        if (json === null) localStorage.removeItem(SESSION_KEY);
        else localStorage.setItem(SESSION_KEY, json);
        useMemory = false;
    } catch {
        useMemory = true;
        memory = json;
    }
}

// Web Locks: exclusividade entre abas. Só existe em https ou localhost.
export function runExclusive(callback) {
    const run = () => callback.invokeMethodAsync('InvokeAsync');
    return navigator.locks ? navigator.locks.request('noteesapp-blazor-refresh', run) : run();
}

// O evento "storage" só dispara nas outras abas; key null = localStorage.clear()
export function watchSession(callback) {
    window.addEventListener('storage', event => {
        if (event.key === SESSION_KEY || event.key === null) callback.invokeMethodAsync('InvokeAsync');
    });
}

const openers = [];

export function showDialog(dialog) {
    if (!dialog || dialog.open) return;
    openers.push(document.activeElement);
    dialog.showModal();
}

// O botão que abriu o modal pode ter sumido (ex.: a nota foi excluída): nesse caso o foco vai para o título da página
export function restoreFocus() {
    const opener = openers.pop();
    // O Blazor avisa antes de tirar o <dialog> do DOM; enquanto ele está lá, o resto da página não aceita foco
    setTimeout(() => {
        const target = opener?.isConnected && opener !== document.body ? opener : document.querySelector('h1');
        target?.focus();
    });
}
