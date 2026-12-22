// src/services/ksef/sessionApi.ts
import { AxiosError } from 'axios';
import { ksefHttpClient, unwrapResponse } from '../apiClient';

export interface LoginRequest {
    nip: string;
    ksefToken: string;
    ksefEnvironment?: 'Test' | 'Production';
}

export interface LoginResponse {
    success: boolean;
    message?: string;
    error?: string;
    data?: {
        nip: string;
        referenceNumber: string;
        accessTokenValidUntil: string;
        refreshTokenValidUntil: string;
    };
}

export interface CloseSessionAndUpoResponse {
    success: boolean;
    error?: string;
    message?: string;
    data?: {
        sessionReferenceNumber: string;
        upoAvailable: boolean;
        upoReferenceNumber?: string;
        upoXml?: string;
        failedInvoiceCount: number;
    };
}

export async function login(request: LoginRequest): Promise<LoginResponse> {
    try {
        const response = await ksefHttpClient.post<LoginResponse>('/login', request);
        return response.data;
    } catch (error) {
        if (error instanceof AxiosError && error.response) {
            return error.response.data as LoginResponse;
        }
        throw error;
    }
}

export async function logout(): Promise<{ success: boolean; message?: string }> {
    try {
        const response = await ksefHttpClient.post('/logout');
        return response.data;
    } catch {
        return { success: true, message: 'Wylogowano lokalnie' };
    }
}

export function closeSessionAndGetUpo(): Promise<CloseSessionAndUpoResponse> {
    return unwrapResponse(ksefHttpClient.post<CloseSessionAndUpoResponse>('/session/close-and-upo'));
}
