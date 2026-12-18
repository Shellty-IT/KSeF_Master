// src/services/externalDraftsApi.ts
import type { AxiosResponse } from 'axios';
import type {
    ExternalDraft,
    ExternalDraftsResponse,
    ExternalDraftResponse,
    ExternalDraftStatus
} from '../types/externalDraft';
import { API_BASE_URL, HTTP_TIMEOUTS } from '../constants/api';
import { createClient, unwrapResponse } from './apiClient';

const draftsHttpClient = createClient(`${API_BASE_URL}/api/v1/import`, HTTP_TIMEOUTS.default);

async function requestDrafts<T>(
    request: Promise<AxiosResponse<T>>,
    connectionErrorMessage: string
): Promise<T | { success: false; error: string }> {
    try {
        return await unwrapResponse(request);
    } catch {
        return { success: false, error: connectionErrorMessage };
    }
}

export function getDrafts(status?: ExternalDraftStatus): Promise<ExternalDraftsResponse> {
    const params = status ? { status } : {};
    return requestDrafts(
        draftsHttpClient.get<ExternalDraftsResponse>('/drafts', { params }),
        'Nie udało się pobrać szkiców'
    );
}

export function approveDraft(id: string): Promise<ExternalDraftResponse> {
    return requestDrafts(
        draftsHttpClient.post<ExternalDraftResponse>(`/drafts/${id}/approve`),
        'Nie udało się zatwierdzić szkicu'
    );
}

export function rejectDraft(id: string, reason: string): Promise<ExternalDraftResponse> {
    return requestDrafts(
        draftsHttpClient.post<ExternalDraftResponse>(`/drafts/${id}/reject`, { reason }),
        'Nie udało się odrzucić szkicu'
    );
}

export function mapDraftToInvoiceForm(draft: ExternalDraft) {
    return {
        invoiceNumber: '',
        issueDate: draft.issueDate,
        saleDate: draft.issueDate,
        seller: {
            nip: draft.sellerNip,
            name: draft.sellerName,
            countryCode: 'PL',
            addressLine1: `${draft.sellerAddress}, ${draft.sellerPostalCode} ${draft.sellerCity}`,
        },
        buyer: {
            nip: draft.buyerNip,
            name: draft.buyerName,
            countryCode: 'PL',
            addressLine1: `${draft.buyerAddress}, ${draft.buyerPostalCode} ${draft.buyerCity}`,
        },
        items: draft.items.map(item => ({
            name: item.name,
            unit: item.unit,
            quantity: item.quantity,
            unitPriceNet: item.quantity > 0 ? item.totalNet / item.quantity : 0,
            vatRate: String(item.vatRate),
        })),
        currency: draft.currency,
        payment: {
            method: 'przelew',
            dueDate: draft.dueDate,
        },
    };
}