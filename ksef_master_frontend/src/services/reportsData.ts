// src/services/reportsData.ts
import { round2 } from '../helpers/money';
import type { Invoice } from '../types/ksef';

export type DocKind = 'issued' | 'received';

export interface ReportInvoice {
    id: string;
    type: DocKind;
    number: string;
    issueDate: string;
    dueDate?: string;
    counterparty: { name: string; nip?: string };
    totals: { net: number; vat: number; gross: number };
    vatRate?: string | number;
    paid?: boolean;
}

const STORAGE_KEY = 'reports:data';

export function getAllReports(): ReportInvoice[] {
    try {
        const raw = localStorage.getItem(STORAGE_KEY);
        if (!raw) return [];
        const arr = JSON.parse(raw);
        return Array.isArray(arr) ? arr : [];
    } catch {
        return [];
    }
}

export function replaceAllReports(list: ReportInvoice[]) {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(list));
}

export function clearAllReports() {
    localStorage.removeItem(STORAGE_KEY);
}

function toReportInvoice(invoice: Invoice, type: DocKind): ReportInvoice {
    const gross = invoice.kwotaBrutto || 0;
    const net = invoice.kwotaNetto || round2(gross / 1.23);
    const vat = invoice.kwotaVat || round2(gross - net);

    return {
        id: invoice.numerKsef || `${type}-${invoice.numerFaktury}-${Date.now()}`,
        type,
        number: invoice.numerFaktury,
        issueDate: invoice.dataWystawienia,
        counterparty: {
            name: invoice.nazwaKontrahenta || 'Nieznany',
            nip: invoice.nipKontrahenta,
        },
        totals: { net, vat, gross },
        vatRate: '23%',
    };
}

export function syncFromKsefData(issuedInvoices: Invoice[], receivedInvoices: Invoice[]): ReportInvoice[] {
    const reports = [
        ...issuedInvoices.map(invoice => toReportInvoice(invoice, 'issued')),
        ...receivedInvoices.map(invoice => toReportInvoice(invoice, 'received')),
    ].sort((a, b) => b.issueDate.localeCompare(a.issueDate));

    replaceAllReports(reports);
    return reports;
}
