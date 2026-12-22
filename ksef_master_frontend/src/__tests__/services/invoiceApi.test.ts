import { AxiosError, type AxiosResponse } from 'axios';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ksefHttpClient, unwrapResponse } from '../../services/apiClient';
import { listIssued, listReceived, type CachedInvoice } from '../../services/ksef/invoiceApi';

function cachedInvoice(overrides: Partial<CachedInvoice>): CachedInvoice {
    return {
        id: 1,
        companyProfileId: 1,
        ksefReferenceNumber: 'KSEF-1',
        nip: '5252161248',
        invoiceType: 'VAT',
        direction: 'issued',
        invoiceNumber: 'FV/1',
        sellerNip: '1111111111',
        sellerName: 'Sprzedawca',
        buyerNip: '2222222222',
        buyerName: 'Nabywca',
        netAmount: 100,
        vatAmount: 23,
        grossAmount: 123,
        currency: 'PLN',
        invoiceDate: '2026-01-10T00:00:00Z',
        acquisitionTimestamp: '2026-01-10T10:00:00Z',
        syncedAt: '2026-01-10T11:00:00Z',
        ksefEnvironment: 'Test',
        invoiceHash: 'hash',
        ...overrides,
    };
}

function mockCachedInvoices(invoices: CachedInvoice[]) {
    vi.spyOn(ksefHttpClient, 'get').mockResolvedValue({
        data: { success: true, data: { invoices, totalCount: invoices.length, fetchedAt: '' } },
    });
}

afterEach(() => vi.restoreAllMocks());

describe('cached invoice lists', () => {
    const issued = cachedInvoice({ ksefReferenceNumber: 'ISSUED' });
    const received = cachedInvoice({ ksefReferenceNumber: 'RECEIVED', direction: 'received' });

    it('uses the buyer as the contractor of an issued invoice', async () => {
        mockCachedInvoices([issued, received]);

        const invoices = await listIssued();

        expect(invoices).toHaveLength(1);
        expect(invoices[0]).toMatchObject({
            numerKsef: 'ISSUED',
            nazwaKontrahenta: 'Nabywca',
            nipKontrahenta: '2222222222',
            nazwaSprzedawcy: 'Sprzedawca',
            dataWystawienia: '2026-01-10',
            kwotaBrutto: 123,
            waluta: 'PLN',
        });
    });

    it('uses the seller as the contractor of a received invoice', async () => {
        mockCachedInvoices([issued, received]);

        const invoices = await listReceived();

        expect(invoices).toHaveLength(1);
        expect(invoices[0]).toMatchObject({
            numerKsef: 'RECEIVED',
            nazwaKontrahenta: 'Sprzedawca',
            nipKontrahenta: '1111111111',
        });
    });

    it('replaces missing values with safe defaults', async () => {
        mockCachedInvoices([cachedInvoice({ invoiceNumber: null, buyerName: null, buyerNip: null, grossAmount: null, invoiceDate: null })]);

        const [invoice] = await listIssued();

        expect(invoice).toMatchObject({
            numerFaktury: '',
            nazwaKontrahenta: '',
            nipKontrahenta: '',
            kwotaBrutto: 0,
            dataWystawienia: '',
        });
    });
});

describe('unwrapResponse', () => {
    it('returns the body of an error response', async () => {
        const body = { success: false, error: 'Nieprawidłowe dane' };
        const error = new AxiosError('Bad Request', undefined, undefined, undefined, { status: 400, data: body } as AxiosResponse);

        await expect(unwrapResponse(Promise.reject(error))).resolves.toEqual(body);
    });

    it('rethrows errors without a response', async () => {
        const error = new AxiosError('Network Error');

        await expect(unwrapResponse(Promise.reject(error))).rejects.toBe(error);
    });
});
