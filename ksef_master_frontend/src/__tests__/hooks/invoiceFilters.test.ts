import { describe, expect, it } from 'vitest';
import { matchesInvoiceFilters } from '../../hooks/useInvoiceFilters';
import { defaultFilters } from '../../types/filters';
import type { Invoice } from '../../types/ksef';

const invoice: Invoice = {
    numerKsef: 'KSEF-1',
    numerFaktury: 'FV/1/2026',
    nazwaKontrahenta: 'Kowalski Sp. z o.o.',
    nipKontrahenta: '5260001228',
    kwotaBrutto: 123,
    waluta: 'EUR',
    dataWystawienia: '2026-01-15',
    status: 'accepted',
};

describe('matchesInvoiceFilters', () => {
    it('accepts every invoice when no filter is set', () => {
        expect(matchesInvoiceFilters(invoice, defaultFilters)).toBe(true);
    });

    it('filters by currency', () => {
        expect(matchesInvoiceFilters(invoice, { ...defaultFilters, currency: 'EUR' })).toBe(true);
        expect(matchesInvoiceFilters(invoice, { ...defaultFilters, currency: 'PLN' })).toBe(false);
    });

    it('treats an invoice without a currency as PLN', () => {
        const withoutCurrency = { ...invoice, waluta: undefined };

        expect(matchesInvoiceFilters(withoutCurrency, { ...defaultFilters, currency: 'PLN' })).toBe(true);
        expect(matchesInvoiceFilters(withoutCurrency, { ...defaultFilters, currency: 'EUR' })).toBe(false);
    });

    it.each([
        [{ dateFrom: '2026-01-16' }],
        [{ dateTo: '2026-01-14' }],
        [{ amountFrom: '124' }],
        [{ amountTo: '122' }],
        [{ contractorNip: '999' }],
        [{ contractorName: 'nowak' }],
        [{ invoiceNumber: 'FV/2' }],
    ])('rejects an invoice outside %o', (filter) => {
        expect(matchesInvoiceFilters(invoice, { ...defaultFilters, ...filter })).toBe(false);
    });
});
