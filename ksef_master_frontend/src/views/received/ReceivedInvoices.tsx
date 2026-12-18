import { useMemo, useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import InvoiceFilters from '../../components/features/invoices/InvoiceFilters';
import FraudBadge from '../../components/features/fraud/FraudBadge';
import KsefStatusAlerts from '../../components/features/ksef/KsefStatusAlerts';
import InvoiceListToolbar from '../../components/features/invoices/InvoiceListToolbar';
import InvoicePagination from '../../components/features/invoices/InvoicePagination';
import InvoicesTable from '../../components/features/invoices/InvoicesTable';
import SyncErrorAlert from '../../components/features/invoices/SyncErrorAlert';
import { listReceived } from '../../services/ksefApi';
import type { Invoice } from '../../types/ksef';
import type { RiskFilter } from '../../types/fraud';
import { useInvoiceFilters } from '../../hooks/useInvoiceFilters';
import { useFraudDetection } from '../../hooks/useFraudDetection';
import { usePagination } from '../../hooks/usePagination';
import { useSyncInvoices } from '../../hooks/useSyncInvoices';
import { useInvoicePdfDownload } from '../../hooks/useInvoicePdfDownload';
import { useAuth } from '../../hooks/useAuth';
import SideNav from '../../components/layout/SideNav';
import TopBar from '../../components/layout/TopBar';
import { AlertCircle } from 'lucide-react';

export default function ReceivedInvoices() {
    const { isKsefConnected, needsCompanySetup } = useAuth();
    const [riskFilter, setRiskFilter] = useState<RiskFilter>('all');
    const { downloadingPdf, download } = useInvoicePdfDownload();

    const query = useQuery<Invoice[], Error>({
        queryKey: ['receivedInvoices'],
        queryFn: () => listReceived(),
        enabled: isKsefConnected,
        staleTime: 60_000,
    });

    const data: Invoice[] = query.data ?? [];
    const { isLoading, isFetching, error } = query;
    const { sync, isSyncing, syncError } = useSyncInvoices({ queryKey: ['receivedInvoices'] });

    const { filters, setFilters, resetFilters, filteredInvoices, selection, toggleSelection, toggleSelectAll, selectedCount } = useInvoiceFilters(data);
    // Risk analysis always uses the complete server result. UI filters must never
    // change duplicate history or the first-seen contractor calculation.
    const { results: fraudResults, summary: fraudSummary, refresh: refreshFraud } = useFraudDetection(data);

    const finalFilteredInvoices = useMemo(() => {
        if (riskFilter === 'all') return filteredInvoices;
        return filteredInvoices.filter(inv => {
            const result = fraudResults.get(inv.numerKsef);
            if (!result) return false;
            return riskFilter === 'suspicious'
                ? result.alertLevel !== 'none'
                : result.alertLevel === riskFilter;
        });
    }, [filteredInvoices, fraudResults, riskFilter]);

    const { page, pageSize, total, totalPages, pageItems, setPage, changePageSize } = usePagination(finalFilteredInvoices);

    function renderRiskStatus(invoice: Invoice) {
        const result = fraudResults.get(invoice.numerKsef);
        return result && <FraudBadge result={result} contractorNip={invoice.nipKontrahenta} onDismiss={refreshFraud} />;
    }

    function getRiskRowClassName(invoice: Invoice): string {
        const alertLevel = fraudResults.get(invoice.numerKsef)?.alertLevel;
        if (alertLevel === 'high') return 'bg-destructive/5';
        if (alertLevel === 'medium') return 'bg-warning/5';
        return '';
    }

    async function handleDownloadPdf(invoice: Invoice) {
        await download(invoice.numerKsef, () => {
            if (!invoice.invoiceHash) return null;
            return {
                source: 'local',
                invoiceNumber: invoice.numerFaktury,
                issueDate: invoice.dataWystawienia,
                invoiceHash: invoice.invoiceHash,
                ksefEnvironment: invoice.ksefEnvironment,
                ksefNumber: invoice.numerKsef,
                seller: {
                    nip: invoice.nipSprzedawcy || invoice.nipKontrahenta,
                    name: invoice.nazwaSprzedawcy || invoice.nazwaKontrahenta || '',
                    address: '',
                },
                buyer: { nip: '', name: '', address: '' },
                totals: { net: invoice.kwotaNetto || 0, vat: invoice.kwotaVat || 0, gross: invoice.kwotaBrutto },
            };
        });
    }

    return (
        <div className="flex h-screen overflow-hidden bg-background">
            <SideNav />
            <main className="flex flex-1 flex-col overflow-hidden">
                <TopBar />
                <div className="flex-1 overflow-y-auto">
                    <div className="mx-auto max-w-7xl space-y-4 p-4 sm:p-8">
                        <header>
                            <h1 className="text-2xl font-bold tracking-tight text-foreground">Faktury odebrane</h1>
                            <p className="mt-1 text-sm text-muted-foreground">Lista dokumentów odebranych w KSeF</p>
                        </header>

                        <KsefStatusAlerts needsCompanySetup={needsCompanySetup} isKsefConnected={isKsefConnected} />

                        <SyncErrorAlert message={syncError} />

                        <section className="ks-card p-4" aria-labelledby="risk-summary-title">
                            <div className="flex flex-col gap-3 lg:flex-row lg:items-center lg:justify-between">
                                <div className="flex items-start gap-2.5">
                                    <AlertCircle className={`mt-0.5 h-4 w-4 shrink-0 ${fraudSummary.total > 0 ? 'text-destructive' : 'text-accent'}`} />
                                    <div>
                                        <h2 id="risk-summary-title" className="text-sm font-semibold text-foreground">Sygnały ryzyka</h2>
                                        <p className="mt-0.5 text-[12px] text-muted-foreground">
                                            {fraudSummary.total > 0
                                                ? `${fraudSummary.total} faktur wymaga weryfikacji. Alert nie przesądza o nieprawidłowości.`
                                                : 'Nie wykryto sygnałów wymagających weryfikacji.'}
                                        </p>
                                    </div>
                                </div>
                                <div className="flex flex-wrap gap-2" role="group" aria-label="Filtr poziomu ryzyka">
                                    {([
                                        { id: 'all', label: 'Wszystkie', count: data.length, cls: 'border-border' },
                                        { id: 'suspicious', label: 'Wymagają uwagi', count: fraudSummary.total, cls: 'border-warning/40' },
                                        { id: 'high', label: 'Wysokie', count: fraudSummary.high, cls: 'border-destructive/40' },
                                        { id: 'medium', label: 'Średnie', count: fraudSummary.medium, cls: 'border-warning/40' },
                                        { id: 'low', label: 'Niskie', count: fraudSummary.low, cls: 'border-border' },
                                    ] as const).map(option => (
                                        <button
                                            key={option.id}
                                            type="button"
                                            aria-pressed={riskFilter === option.id}
                                            className={`inline-flex items-center gap-1.5 rounded-lg border px-3 py-1.5 text-[12px] font-medium transition ${option.cls} ${
                                                riskFilter === option.id
                                                    ? 'bg-primary text-primary-foreground shadow-sm'
                                                    : 'bg-card text-muted-foreground hover:bg-secondary hover:text-foreground'
                                            }`}
                                            onClick={() => { setRiskFilter(option.id); setPage(1); }}
                                        >
                                            {option.label}
                                            <span className={`rounded-full px-1.5 py-0.5 text-[10px] ${riskFilter === option.id ? 'bg-white/15' : 'bg-muted'}`}>
                                                {option.count}
                                            </span>
                                        </button>
                                    ))}
                                </div>
                            </div>
                        </section>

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

                        <InvoiceFilters filters={filters} onChange={(next) => { setFilters(next); setPage(1); }} onReset={() => { resetFilters(); setPage(1); }} />

                        <InvoicesTable
                            invoices={pageItems}
                            contractorNipLabel="NIP sprzedawcy"
                            isLoading={isLoading}
                            hasError={error !== null}
                            isKsefConnected={isKsefConnected}
                            selection={selection}
                            onToggleSelection={toggleSelection}
                            onToggleSelectAll={toggleSelectAll}
                            downloadingInvoiceId={downloadingPdf}
                            canDownloadPdf={invoice => Boolean(invoice.invoiceHash)}
                            onDownloadPdf={handleDownloadPdf}
                            renderStatus={renderRiskStatus}
                            getRowClassName={getRiskRowClassName}
                        />

                        <InvoicePagination page={page} totalPages={totalPages} total={total} pageSize={pageSize} onPageChange={setPage} />
                    </div>
                </div>
            </main>
        </div>
    );
}
