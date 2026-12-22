import { beforeEach, describe, expect, it } from 'vitest';
import { STORAGE_KEYS } from '../../constants/storage';
import { createLocalBackup, restoreLocalBackup } from '../../services/localBackup';

describe('local backup', () => {
    beforeEach(() => localStorage.clear());

    it('never exports the application session token', () => {
        localStorage.setItem(STORAGE_KEYS.authToken, 'session-token');
        localStorage.setItem(STORAGE_KEYS.clients, '[]');

        expect(JSON.parse(createLocalBackup())).toEqual({ [STORAGE_KEYS.clients]: '[]' });
    });

    it('restores data without replacing the current session', () => {
        localStorage.setItem(STORAGE_KEYS.authToken, 'current-token');
        localStorage.setItem('removed', 'value');

        restoreLocalBackup(JSON.stringify({
            [STORAGE_KEYS.authToken]: 'old-token',
            [STORAGE_KEYS.clients]: '[]',
            removed: null,
        }));

        expect(localStorage.getItem(STORAGE_KEYS.authToken)).toBe('current-token');
        expect(localStorage.getItem(STORAGE_KEYS.clients)).toBe('[]');
        expect(localStorage.getItem('removed')).toBeNull();
    });

    it.each(['not json', 'null', '5'])('rejects an invalid backup: %s', (content) => {
        expect(() => restoreLocalBackup(content)).toThrow();
    });
});
