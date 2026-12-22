// src/services/ksef/invoiceApi.ts
import { ksefHttpClient, ksefHttpClientLong, unwrapResponse } from '../apiClient';
import type { Invoice } from '../../types/ksef';
import type { CreateInvoiceRequest } from '../../types/invoice';

export type KsefDateType = 'Issue' | 'Invoicing' | 'PermanentStorage';

export interface InvoiceQueryRequest {
    subjectType: 'Subject1' | 'Subject2';
    dateRange: {
        dateType: KsefDateType;
        from: string;
        to: string;
    };
}

export interface InvoiceMetadata {
    ksefNumber: string;
    invoiceNumber: string | null;
    issueDate: string | null;
    invoicingDate: string | null;
    acquisitionDate: string | null;
    permanentStorageDate: string | null;
    seller: { nip: string | null; name: string | null } | null;
    buyer: { identifier: { type: string; value: string } | null; name: string | null } | null;
    netAmount: number | null;
    grossAmount: number | null;
    vatAmount: number | null;
    currency: string | null;
    invoicingMode: 'Online' | 'Offline' | null;
    invoiceType: string | null;
    formCode: { systemCode: string; schemaVersion: string; value: string } | null;
    isSelfInvoicing: boolean;
    hasAttachment: boolean;
    invoiceHash: string | null;
}

export interface InvoiceQueryResponse {
    success: boolean;
    error?: string;
    data?: {
        hasMore: boolean;
        isTruncated: boolean;
        permanentStorageHwmDate: string | null;
        invoices: InvoiceMetadata[];
        totalCount: number;
        pagesProcessed: number;
    };
}

export interface SendInvoiceResponse {
    success: boolean;
    error?: string;
    message?: string;
    data?: {
        elementReferenceNumber: string;
        ksefNumber?: string;
        processingCode?: number;
        processingDescription?: string;
        invoiceHash?: string;
    };
}

export interface SyncInvoicesResponse {
    success: boolean;
    error?: string;
    data?: {
        issued: { newCount: number; totalFetched: number };
        received: { newCount: number; totalFetched: number };
        hasMore: boolean;
        syncedAt: string;
    };
}

type InvoiceDirection = 'issued' | 'received';

export interface CachedInvoice {
    id: number;
    companyProfileId: number;
    ksefReferenceNumber: string;
    nip: string;
    invoiceType: string;
    direction: InvoiceDirection;
    invoiceNumber: string | null;
    sellerNip: string | null;
    sellerName: string | null;
    buyerNip: string | null;
    buyerName: string | null;
    netAmount: number | null;
    vatAmount: number | null;
    grossAmount: number | null;
    currency: string | null;
    invoiceDate: string | null;
    acquisitionTimestamp: string;
    syncedAt: string;
    ksefEnvironment: string;
    invoiceHash: string | null;
}

export interface CachedInvoicesResponse {
    success: boolean;
    error?: string;
    data?: {
        invoices: CachedInvoice[];
        totalCount: number;
        fetchedAt: string;
    };
}

export function getInvoices(request: InvoiceQueryRequest): Promise<InvoiceQueryResponse> {
    return unwrapResponse(ksefHttpClient.post<InvoiceQueryResponse>('/invoices', request));
}

function getCachedInvoices(): Promise<CachedInvoicesResponse> {
    return unwrapResponse(ksefHttpClient.get<CachedInvoicesResponse>('/invoices/cached'));
}

export function syncInvoices(): Promise<SyncInvoicesResponse> {
    return unwrapResponse(ksefHttpClientLong.post<SyncInvoicesResponse>('/invoices/sync'));
}

export function sendInvoice(invoice: CreateInvoiceRequest): Promise<SendInvoiceResponse> {
    return unwrapResponse(ksefHttpClient.post<SendInvoiceResponse>('/invoice/send', invoice));
}

export function toInvoice(cached: CachedInvoice): Invoice {
    const contractor = cached.direction === 'issued'
        ? { name: cached.buyerName, nip: cached.buyerNip }
        : { name: cached.sellerName, nip: cached.sellerNip };

    return {
        numerKsef: cached.ksefReferenceNumber,
        numerFaktury: cached.invoiceNumber || '',
        nazwaKontrahenta: contractor.name || '',
        nipKontrahenta: contractor.nip || '',
        kwotaBrutto: cached.grossAmount || 0,
        waluta: cached.currency || undefined,
        dataWystawienia: cached.invoiceDate?.split('T')[0] || '',
        status: 'accepted',
        kwotaNetto: cached.netAmount || undefined,
        kwotaVat: cached.vatAmount || undefined,
        nazwaSprzedawcy: cached.sellerName || undefined,
        nipSprzedawcy: cached.sellerNip || undefined,
        invoiceHash: cached.invoiceHash || undefined,
        ksefEnvironment: cached.ksefEnvironment,
    };
}

async function listCachedInvoices(direction: InvoiceDirection): Promise<Invoice[]> {
    const response = await getCachedInvoices();
    if (!response.success || !response.data) return [];

    return response.data.invoices
        .filter(invoice => invoice.direction === direction)
        .map(toInvoice);
}

export function listIssued(): Promise<Invoice[]> {
    return listCachedInvoices('issued');
}

export function listReceived(): Promise<Invoice[]> {
    return listCachedInvoices('received');
}
