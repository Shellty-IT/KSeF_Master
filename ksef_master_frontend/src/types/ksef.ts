// src/types/ksef.ts

export type UpoStatus = 'accepted' | 'pending' | 'rejected';

export interface Invoice {
    numerKsef: string;
    numerFaktury: string;
    nazwaKontrahenta?: string;
    nipKontrahenta: string;
    kwotaBrutto: number;
    waluta?: string;
    dataWystawienia: string;
    status: UpoStatus;
    invoiceHash?: string;
    kwotaNetto?: number;
    kwotaVat?: number;
    nazwaSprzedawcy?: string;
    nipSprzedawcy?: string;
    ksefEnvironment?: string;
}
