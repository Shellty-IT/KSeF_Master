import { STORAGE_KEYS } from '../constants/storage';

export function createLocalBackup(): string {
    const snapshot: Record<string, string | null> = {};
    for (let i = 0; i < localStorage.length; i++) {
        const key = localStorage.key(i);
        if (!key || key === STORAGE_KEYS.authToken) continue;
        snapshot[key] = localStorage.getItem(key);
    }
    return JSON.stringify(snapshot, null, 2);
}

export function restoreLocalBackup(json: string): void {
    const snapshot: unknown = JSON.parse(json);
    if (typeof snapshot !== 'object' || snapshot === null) {
        throw new Error('Nieprawidłowy plik backupu.');
    }

    for (const [key, value] of Object.entries(snapshot)) {
        if (key === STORAGE_KEYS.authToken) continue;
        if (typeof value === 'string') localStorage.setItem(key, value);
        else if (value === null) localStorage.removeItem(key);
    }
}
