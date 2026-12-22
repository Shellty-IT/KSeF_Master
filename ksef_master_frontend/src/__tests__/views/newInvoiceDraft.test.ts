import { beforeEach, describe, expect, it } from 'vitest';
import { defaultSettings, saveSeller, saveSettings } from '../../services/settings';
import { sumTotals } from '../../helpers/vat';
import { validateInvoiceDraft } from '../../views/new/invoiceValidation';
import { addDays, createEmptyDraft } from '../../views/new/utils';

describe('createEmptyDraft', () => {
    beforeEach(() => localStorage.clear());

    it('uses built-in defaults when no settings are saved', () => {
        const draft = createEmptyDraft('5260001228');

        expect(draft.place).toBe('Warszawa');
        expect(draft.payment).toMatchObject({ method: 'przelew', dueDays: 14 });
        expect(draft.seller).toEqual({ name: '', address: '', bankAccount: '', nip: '5260001228' });
    });

    it('applies the saved invoice defaults and seller profile', () => {
        saveSettings({
            ...defaultSettings,
            invoicing: {
                ...defaultSettings.invoicing,
                placeDefault: 'Gdańsk',
                dueDaysDefault: 30,
                paymentMethodDefault: 'gotówka',
            },
        });
        saveSeller({ name: 'Firma', address: 'ul. Prosta 1', bankAccount: '1'.repeat(26) });

        const draft = createEmptyDraft('5260001228');

        expect(draft.place).toBe('Gdańsk');
        expect(draft.payment).toMatchObject({
            method: 'gotówka',
            dueDays: 30,
            dueDate: addDays(draft.issueDate, 30),
            bankAccount: '1'.repeat(26),
        });
        expect(draft.seller.name).toBe('Firma');
    });
});

describe('validateInvoiceDraft', () => {
    beforeEach(() => localStorage.clear());

    function completeDraft() {
        const draft = createEmptyDraft('5252161248');
        draft.seller = { ...draft.seller, name: 'Firma', address: 'ul. Prosta 1' };
        draft.buyer = { name: 'Nabywca', nip: '5260250274', address: 'ul. Długa 2' };
        draft.lines = [{ ...draft.lines[0], name: 'Usługa', priceNet: 100 }];
        draft.payment.bankAccount = '1'.repeat(26);
        return draft;
    }

    it('accepts a complete draft', () => {
        const draft = completeDraft();
        expect(validateInvoiceDraft(draft, sumTotals(draft.lines))).toEqual([]);
    });

    it('requires a unit of measure', () => {
        const draft = completeDraft();
        draft.lines[0].unit = ' ';
        expect(validateInvoiceDraft(draft, sumTotals(draft.lines))).toEqual(['Pozycja #1: jednostka miary jest wymagana.']);
    });

    it('requires a legal basis for VAT-exempt lines', () => {
        const draft = completeDraft();
        draft.lines[0].vatRate = 'ZW';
        expect(validateInvoiceDraft(draft, sumTotals(draft.lines))).toEqual([
            'Dla stawki ZW podaj podstawę prawną zwolnienia z VAT.',
        ]);

        draft.vatExemptionReason = 'art. 113 ust. 1 ustawy o VAT';
        expect(validateInvoiceDraft(draft, sumTotals(draft.lines))).toEqual([]);
    });

    it('requires a 26-digit bank account only for transfers', () => {
        const draft = completeDraft();
        draft.payment.bankAccount = '123';
        expect(validateInvoiceDraft(draft, sumTotals(draft.lines))).toEqual(['Rachunek bankowy musi mieć 26 cyfr.']);

        draft.payment.method = 'gotówka';
        expect(validateInvoiceDraft(draft, sumTotals(draft.lines))).toEqual([]);
    });
});
