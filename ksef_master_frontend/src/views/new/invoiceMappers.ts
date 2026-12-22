import { calcLine, type Totals, type VatRate } from '../../helpers/vat';
import type { CreateInvoiceRequest, SentInvoiceRecord } from '../../types/invoice';
import type { InvoiceDraft, InvoiceLineDraft, Party } from './types';

interface SubmissionDetails {
    elementReferenceNumber?: string;
    invoiceHash?: string;
    ksefEnvironment?: string;
    sentAt: string;
}

function toKsefVatRate(vatRate: VatRate): string {
    return String(vatRate).toLowerCase();
}

function toRequestParty(party: Party): CreateInvoiceRequest['seller'] {
    return {
        nip: party.nip,
        name: party.name,
        countryCode: 'PL',
        addressLine1: party.address,
    };
}

function toSentItem(line: InvoiceLineDraft) {
    const { net, vat, gross } = calcLine(line);
    return {
        name: line.name,
        unit: line.unit,
        quantity: line.qty,
        unitPriceNet: line.priceNet,
        vatRate: String(line.vatRate),
        netValue: net,
        vatValue: vat,
        grossValue: gross,
    };
}

export function toCreateInvoiceRequest(draft: InvoiceDraft): CreateInvoiceRequest {
    return {
        invoiceNumber: draft.number,
        issueDate: draft.issueDate,
        saleDate: draft.sellDate,
        seller: toRequestParty(draft.seller),
        buyer: toRequestParty(draft.buyer),
        items: draft.lines.map(line => ({
            name: line.name,
            unit: line.unit,
            quantity: line.qty,
            unitPriceNet: line.priceNet,
            discountPercent: line.discount || 0,
            vatRate: toKsefVatRate(line.vatRate),
        })),
        currency: draft.currency,
        vatExemptionReason: draft.vatExemptionReason,
        issuePlace: draft.place,
        payment: {
            method: draft.payment.method,
            dueDate: draft.payment.dueDate,
            bankAccount: draft.payment.bankAccount,
        },
    };
}

export function toSentInvoiceRecord(
    draft: InvoiceDraft,
    totals: Totals,
    submission: SubmissionDetails
): SentInvoiceRecord {
    return {
        invoiceNumber: draft.number,
        elementReferenceNumber: submission.elementReferenceNumber || 'oczekuje',
        sentAt: submission.sentAt,
        sellerNip: draft.seller.nip,
        buyerNip: draft.buyer.nip,
        buyerName: draft.buyer.name,
        grossAmount: totals.gross,
        invoiceHash: submission.invoiceHash || undefined,
        ksefEnvironment: submission.ksefEnvironment,
        issueDate: draft.issueDate,
        saleDate: draft.sellDate,
        issuePlace: draft.place,
        sellerName: draft.seller.name,
        sellerAddress: draft.seller.address,
        sellerBankAccount: draft.payment.bankAccount,
        buyerAddress: draft.buyer.address,
        items: draft.lines.map(toSentItem),
        totals,
        paymentMethod: draft.payment.method,
        paymentDueDate: draft.payment.dueDate,
        paymentBankAccount: draft.payment.bankAccount,
    };
}
