import { describe, expect, it } from 'vitest';
import { sumTotals } from '../../helpers/vat';
import { toCreateInvoiceRequest, toSentInvoiceRecord } from '../../views/new/invoiceMappers';
import type { InvoiceDraft } from '../../views/new/types';

const draft: InvoiceDraft = {
    number: 'FV/2026/01/001',
    place: 'Warszawa',
    issueDate: '2026-01-10',
    sellDate: '2026-01-09',
    currency: 'PLN',
    seller: { nip: '5252161248', name: 'Sprzedawca', address: 'ul. Prosta 1, 00-001 Warszawa' },
    buyer: { nip: '5260250274', name: 'Nabywca', address: 'ul. Krzywa 2, 00-002 Warszawa' },
    lines: [
        { name: 'Usługa', qty: 2, unit: 'szt.', priceNet: 100, vatRate: 23, discount: 10 },
        { name: 'Szkolenie', qty: 1, unit: 'godz.', priceNet: 50, vatRate: 'ZW' },
    ],
    payment: { method: 'przelew', dueDays: 14, dueDate: '2026-01-24', bankAccount: '11222233334444555566667777' },
};

describe('toCreateInvoiceRequest', () => {
    it('maps parties, dates and payment', () => {
        expect(toCreateInvoiceRequest(draft)).toMatchObject({
            invoiceNumber: 'FV/2026/01/001',
            issueDate: '2026-01-10',
            saleDate: '2026-01-09',
            issuePlace: 'Warszawa',
            seller: { nip: '5252161248', countryCode: 'PL', addressLine1: 'ul. Prosta 1, 00-001 Warszawa' },
            buyer: { nip: '5260250274', countryCode: 'PL', addressLine1: 'ul. Krzywa 2, 00-002 Warszawa' },
            payment: { method: 'przelew', dueDate: '2026-01-24', bankAccount: '11222233334444555566667777' },
        });
    });

    it('uses KSeF rate codes and defaults a missing discount to zero', () => {
        const { items } = toCreateInvoiceRequest(draft);

        expect(items.map(item => item.vatRate)).toEqual(['23', 'zw']);
        expect(items.map(item => item.discountPercent)).toEqual([10, 0]);
    });
});

describe('toSentInvoiceRecord', () => {
    const totals = sumTotals(draft.lines);
    const sentAt = '2026-01-10T12:00:00.000Z';

    it('stores calculated item values and totals', () => {
        const record = toSentInvoiceRecord(draft, totals, { elementReferenceNumber: 'REF-1', invoiceHash: 'hash', sentAt });

        expect(record).toMatchObject({ elementReferenceNumber: 'REF-1', invoiceHash: 'hash', sentAt, grossAmount: 271.4 });
        expect(record.items).toEqual([
            { name: 'Usługa', unit: 'szt.', quantity: 2, unitPriceNet: 100, vatRate: '23', netValue: 180, vatValue: 41.4, grossValue: 221.4 },
            { name: 'Szkolenie', unit: 'godz.', quantity: 1, unitPriceNet: 50, vatRate: 'ZW', netValue: 50, vatValue: 0, grossValue: 50 },
        ]);
    });

    it('marks a submission without a reference number as pending', () => {
        expect(toSentInvoiceRecord(draft, totals, { sentAt }).elementReferenceNumber).toBe('oczekuje');
    });
});
