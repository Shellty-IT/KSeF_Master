// src/utils/sentInvoicesStorage.ts
import { STORAGE_KEYS } from '../constants/storage';
import type { SentInvoiceRecord } from '../types/invoice';

const MAX_STORED_INVOICES = 100;

export function loadSentInvoices(): SentInvoiceRecord[] {
    try {
        const raw = localStorage.getItem(STORAGE_KEYS.sentInvoices);
        return raw ? JSON.parse(raw) : [];
    } catch {
        return [];
    }
}

export function saveSentInvoice(record: SentInvoiceRecord): void {
    try {
        const records = [record, ...loadSentInvoices()].slice(0, MAX_STORED_INVOICES);
        localStorage.setItem(STORAGE_KEYS.sentInvoices, JSON.stringify(records));
    } catch {
        // fallback
    }
}
