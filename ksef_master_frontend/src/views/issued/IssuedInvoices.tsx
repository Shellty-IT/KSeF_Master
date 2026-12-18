import { useMemo } from 'react';
import { useQuery, keepPreviousData } from '@tanstack/react-query';
import InvoiceFilters from '../../components/features/invoices/InvoiceFilters';
import KsefStatusAlerts from '../../components/features/ksef/KsefStatusAlerts';
import InvoiceListToolbar from '../../components/features/invoices/InvoiceListToolbar';
import InvoicePagination from '../../components/features/invoices/InvoicePagination';
import InvoicesTable from '../../components/features/invoices/InvoicesTable';
import SyncErrorAlert from '../../components/features/invoices/SyncErrorAlert';
import { listIssued } from '../../services/ksefApi';
import type { Invoice } from '../../types/ksef';
import type { SentInvoiceRecord } from '../../types/invoice';
import { useInvoiceFilters } from '../../hooks/useInvoiceFilters';
import { usePagination } from '../../hooks/usePagination';
import { useSyncInvoices } from '../../hooks/useSyncInvoices';
import { useInvoicePdfDownload } from '../../hooks/useInvoicePdfDownload';
import { useAuth } from '../../hooks/useAuth';
import SideNav from '../../components/layout/SideNav';
import TopBar from '../../components/layout/TopBar';
import { loadSentInvoices } from '../../utils/sentInvoicesStorage';

export default function IssuedInvoices() {
    const { isKsefConnected, needsCompanySetup, ksefEnvironment } = useAuth();
    const { downloadingPdf, download } = useInvoicePdfDownload();

    const sentInvoices = useMemo(() => loadSentInvoices(), []);

    const { data: invoices = [], isLoading, isFetching, error } = useQuery<Invoice[]>({
        queryKey: ['issuedInvoices'],
        queryFn: () => listIssued(),
        enabled: isKsefConnected,
        placeholderData: keepPreviousData,
    });

    const { sync, isSyncing, syncError } = useSyncInvoices({ queryKey: ['issuedInvoices'] });
    const { filters, setFilters, resetFilters, filteredInvoices, selection, toggleSelection, toggleSelectAll, selectedCount } = useInvoiceFilters(invoices);

    const { page, pageSize, total, totalPages, pageItems, setPage, changePageSize } = usePagination(filteredInvoices);

    function findLocalData(invoice: Invoice): SentInvoiceRecord | undefined {
        return sentInvoices.find(s => s.invoiceNumber === invoice.numerFaktury);
    }

    function canDownloadPdf(invoice: Invoice): boolean {
        const localData = findLocalData(invoice);
        return !!(localData?.invoiceHash || invoice.invoiceHash);
    }

    async function handleDownloadPdf(invoice: Invoice) {
        await download(invoice.numerKsef, () => {
            const localData = findLocalData(invoice);
            if (localData?.invoiceHash) {
                return {
                    source: 'local', invoiceNumber: localData.invoiceNumber, issueDate: localData.issueDate,
                    saleDate: localData.saleDate, issuePlace: localData.issuePlace, invoiceHash: localData.invoiceHash,
                    ksefEnvironment: localData.ksefEnvironment || invoice.ksefEnvironment || ksefEnvironment,
                    ksefNumber: invoice.numerKsef,
                    seller: { nip: localData.sellerNip, name: localData.sellerName || '', address: localData.sellerAddress || '', bankAccount: localData.sellerBankAccount },
                    buyer: { nip: localData.buyerNip, name: localData.buyerName, address: localData.buyerAddress || '' },
                    items: localData.items,
                    totals: localData.totals,
                    payment: { method: localData.paymentMethod || 'przelew', dueDate: localData.paymentDueDate, bankAccount: localData.paymentBankAccount },
                };
            }
            if (invoice.invoiceHash) {
                return {
                    source: 'local', invoiceNumber: invoice.numerFaktury, issueDate: invoice.dataWystawienia,
                    invoiceHash: invoice.invoiceHash, ksefNumber: invoice.numerKsef,
                    ksefEnvironment: invoice.ksefEnvironment || ksefEnvironment,
                    seller: { nip: invoice.nipSprzedawcy || '', name: invoice.nazwaSprzedawcy || '', address: '' },
                    buyer: { nip: invoice.nipKontrahenta, name: invoice.nazwaKontrahenta || '', address: '' },
                    totals: { net: invoice.kwotaNetto || 0, vat: invoice.kwotaVat || 0, gross: invoice.kwotaBrutto },
                };
            }
            return null;
        });
    }

    return (
        <div className="flex h-screen overflow-hidden bg-background">
            <SideNav />
            <main className="flex flex-1 flex-col overflow-hidden">
                <TopBar />
                <div className="flex-1 overflow-y-auto">
                    <div className="mx-auto max-w-7xl space-y-4 p-8">
                        <header>
                            <h1 className="text-2xl font-bold tracking-tight text-foreground">Faktury wystawione</h1>
                            <p className="mt-1 text-sm text-muted-foreground">Lista dokumentów wystawionych w KSeF</p>
                        </header>

                        <KsefStatusAlerts needsCompanySetup={needsCompanySetup} isKsefConnected={isKsefConnected} />

                        <SyncErrorAlert message={syncError} />

                        <InvoiceListToolbar
                            selectedCount={selectedCount}
                            total={total}
                            isRefreshing={isFetching && !isLoading}
                            pageSize={pageSize}
                            onPageSizeChange={changePageSize}
                            isKsefConnected={isKsefConnected}
                            isSyncing={isSyncing}
                            onSync={sync}
                        />

                        <InvoiceFilters filters={filters} onChange={setFilters} onReset={resetFilters} />

                        <InvoicesTable
                            invoices={pageItems}
                            contractorNipLabel="NIP nabywcy"
                            isLoading={isLoading}
                            hasError={error !== null}
                            isKsefConnected={isKsefConnected}
                            selection={selection}
                            onToggleSelection={toggleSelection}
                            onToggleSelectAll={toggleSelectAll}
                            downloadingInvoiceId={downloadingPdf}
                            canDownloadPdf={canDownloadPdf}
                            onDownloadPdf={handleDownloadPdf}
                        />

                        <InvoicePagination page={page} totalPages={totalPages} total={total} pageSize={pageSize} onPageChange={setPage} />
                    </div>
                </div>
            </main>
        </div>
    );
}
