import { useEffect, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { sanitizeNip } from '../../../helpers/nip';
import { sendInvoice } from '../../../services/ksefApi';
import { approveDraft } from '../../../services/externalDraftsApi';
import { useAuth } from '../../../hooks/useAuth';
import { useInvoiceTotals } from './useInvoiceTotals';
import { useInvoiceValidation } from './useInvoiceValidation';
import type { InvoiceDraft, InvoiceLineDraft } from '../types';
import type { PartyValue } from '../../../components/features/clients/ContractorSelect';
import { DRAFT_KEY, emptyLine } from '../constants';
import { toCreateInvoiceRequest, toSentInvoiceRecord } from '../invoiceMappers';
import { addDays, loadDraft, loadImportedData, saveDraft, createEmptyDraft } from '../utils';
import { STORAGE_KEYS } from '../../../constants/storage';
import { saveSentInvoice } from '../../../utils/sentInvoicesStorage';

interface InitialState {
    draft: InvoiceDraft;
    importedDraftId: string | null;
}

function loadInitialState(sessionNip: string | null, isImported: boolean): InitialState {
    const imported = isImported ? loadImportedData() : null;
    if (imported) {
        return { draft: imported.draft, importedDraftId: imported.draftId };
    }
    return {
        draft: loadDraft(sessionNip) ?? createEmptyDraft(sessionNip),
        importedDraftId: null,
    };
}

export default function useNewInvoice() {
    const { nip: sessionNip, isAuthenticated, ksefEnvironment } = useAuth();
    const [searchParams] = useSearchParams();
    const isImported = searchParams.get('source') === 'imported';
    const { validate } = useInvoiceValidation();

    const [initial] = useState(() => loadInitialState(sessionNip, isImported));
    const [importedDraftId, setImportedDraftId] = useState(initial.importedDraftId);
    const [draft, setDraft] = useState(initial.draft);
    const [errors, setErrors] = useState<string[]>([]);
    const [info, setInfo] = useState<string | null>(null);
    const [isSending, setIsSending] = useState(false);
    const [invoiceSent, setInvoiceSent] = useState(false);

    const totals = useInvoiceTotals(draft.lines);

    useEffect(() => {
        if (isImported) sessionStorage.removeItem(STORAGE_KEYS.importedInvoiceData);
    }, [isImported]);

    useEffect(() => {
        if (sessionNip && draft.seller.nip !== sessionNip) {
            setDraft(prev => ({
                ...prev,
                seller: { ...prev.seller, nip: sessionNip },
            }));
        }
    }, [sessionNip, draft.seller.nip]);

    useEffect(() => {
        if (isImported) return;

        const timer = setTimeout(() => {
            try {
                saveDraft(draft);
            } catch {
                // noop
            }
        }, 1000);

        return () => clearTimeout(timer);
    }, [draft, isImported]);

    useEffect(() => {
        setDraft(prev => ({
            ...prev,
            payment: {
                ...prev.payment,
                dueDate: addDays(prev.issueDate, prev.payment.dueDays),
            },
        }));
    }, [draft.issueDate, draft.payment.dueDays]);

    function updateBuyer(v: PartyValue) {
        setDraft(prev => ({
            ...prev,
            buyer: {
                name: v.name,
                nip: sanitizeNip(v.nip),
                address: v.address,
                bankAccount: v.bankAccount,
            },
        }));
    }

    function updateLine(index: number, patch: Partial<InvoiceLineDraft>) {
        setDraft(prev => ({
            ...prev,
            lines: prev.lines.map((l, i) => (i === index ? { ...l, ...patch } : l)),
        }));
    }

    function addLine() {
        setDraft(prev => ({ ...prev, lines: [...prev.lines, { ...emptyLine }] }));
    }

    function removeLine(index: number) {
        setDraft(prev => ({
            ...prev,
            lines: prev.lines.filter((_, i) => i !== index),
        }));
    }

    function saveDraftToStorage() {
        try {
            saveDraft(draft);
            setInfo('Szkic zapisany lokalnie.');
            setTimeout(() => setInfo(null), 2000);
        } catch {
            setInfo('Nie udało się zapisać szkicu.');
            setTimeout(() => setInfo(null), 2000);
        }
    }

    function clearForm() {
        localStorage.removeItem(DRAFT_KEY);
        sessionStorage.removeItem(STORAGE_KEYS.importedDraftId);
        setImportedDraftId(null);
        setInvoiceSent(false);
        setDraft(createEmptyDraft(sessionNip));
        setErrors([]);
    }

    function handlePrint() {
        const errs = validate(draft, totals);
        setErrors(errs);
        if (errs.length > 0) return;
        setTimeout(() => window.print(), 100);
    }

    async function handleSendToKsef() {
        if (!isAuthenticated) {
            setErrors(['Musisz być zalogowany do KSeF, aby wysłać fakturę.']);
            return;
        }

        const errs = validate(draft, totals);
        setErrors(errs);
        if (errs.length > 0) return;

        setIsSending(true);
        setInfo('Wysyłanie faktury do KSeF...');

        try {
            const sendResponse = await sendInvoice(toCreateInvoiceRequest(draft));

            if (!sendResponse.success) {
                throw new Error(sendResponse.error || 'Nie udało się wysłać faktury');
            }

            const refNumber = sendResponse.data?.elementReferenceNumber;

            saveSentInvoice(toSentInvoiceRecord(draft, totals, {
                elementReferenceNumber: refNumber,
                invoiceHash: sendResponse.data?.invoiceHash,
                ksefEnvironment,
                sentAt: new Date().toISOString(),
            }));

            if (importedDraftId) {
                approveDraft(importedDraftId).catch(() => {});
                sessionStorage.removeItem(STORAGE_KEYS.importedDraftId);
                setImportedDraftId(null);
            }

            if (refNumber) {
                setInfo(`✅ Faktura wysłana do KSeF! Numer referencyjny: ${refNumber}`);
            } else {
                setInfo('✅ Faktura została przyjęta do przetwarzania w KSeF.');
            }

            setInvoiceSent(true);

            setTimeout(() => {
                if (window.confirm('Faktura została wysłana. Czy chcesz wyczyścić formularz?')) {
                    clearForm();
                }
            }, 1500);
        } catch (error) {
            const errorMessage = error instanceof Error ? error.message : 'Nieznany błąd';
            setErrors([`Błąd wysyłki do KSeF: ${errorMessage}`]);
            setInfo(null);
        } finally {
            setIsSending(false);
        }
    }

    return {
        draft,
        setDraft,
        errors,
        info,
        isSending,
        isAuthenticated,
        isImported,
        invoiceSent,
        totals,
        updateBuyer,
        updateLine,
        addLine,
        removeLine,
        saveDraftToStorage,
        clearForm,
        handlePrint,
        handleSendToKsef,
    };
}
