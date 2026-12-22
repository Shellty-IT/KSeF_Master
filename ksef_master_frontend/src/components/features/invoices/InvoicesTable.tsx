import type { ReactNode } from 'react';
import { FileDown, Loader2 } from 'lucide-react';
import type { SelectionState } from '../../../types/filters';
import type { Invoice } from '../../../types/ksef';

interface InvoicesTableProps {
    invoices: Invoice[];
    contractorNipLabel: string;
    isLoading: boolean;
    hasError: boolean;
    isKsefConnected: boolean;
    selection: SelectionState;
    onToggleSelection: (invoiceId: string) => void;
    onToggleSelectAll: () => void;
    downloadingInvoiceId: string | null;
    canDownloadPdf: (invoice: Invoice) => boolean;
    onDownloadPdf: (invoice: Invoice) => void;
    renderStatus?: (invoice: Invoice) => ReactNode;
    getRowClassName?: (invoice: Invoice) => string;
}

export default function InvoicesTable({
    invoices,
    contractorNipLabel,
    isLoading,
    hasError,
    isKsefConnected,
    selection,
    onToggleSelection,
    onToggleSelectAll,
    downloadingInvoiceId,
    canDownloadPdf,
    onDownloadPdf,
    renderStatus,
    getRowClassName,
}: InvoicesTableProps) {
    return (
        <div className="ks-card overflow-hidden">
            <div className="overflow-x-auto">
                {isLoading && (
                    <div className="flex items-center justify-center gap-2 py-12 text-sm text-muted-foreground">
                        <Loader2 className="h-4 w-4 animate-spin" /> Pobieranie faktur z KSeF...
                    </div>
                )}
                {hasError && (
                    <div className="px-6 py-4 text-sm text-destructive">
                        Nie udało się pobrać faktur. Sprawdź, czy serwer backendu jest uruchomiony.
                    </div>
                )}
                {!isLoading && !hasError && (
                    <table className="w-full text-sm">
                        <thead className="ks-table-header">
                            <tr>
                                <th className="px-4 py-3 text-left">
                                    <input type="checkbox"
                                        checked={selection.isAllSelected && invoices.length > 0}
                                        onChange={onToggleSelectAll} title="Zaznacz wszystkie"
                                        className="rounded" />
                                </th>
                                {renderStatus && <th className="px-2 py-3">Status</th>}
                                <th>Data</th>
                                <th>Nr KSeF</th>
                                <th>Nr faktury</th>
                                <th>{contractorNipLabel}</th>
                                <th>Nazwa</th>
                                <th className="text-right">Brutto</th>
                                <th className="text-center">PDF</th>
                            </tr>
                        </thead>
                        <tbody className="divide-y divide-border">
                            {invoices.length > 0 ? (
                                invoices.map((invoice) => {
                                    const isSelected = selection.selectedIds.has(invoice.numerKsef);
                                    const isDownloading = downloadingInvoiceId === invoice.numerKsef;
                                    const canDownload = canDownloadPdf(invoice);
                                    return (
                                        <tr key={invoice.numerKsef}
                                            className={`transition-colors hover:bg-muted/30 ${isSelected ? 'bg-accent/5' : ''} ${getRowClassName?.(invoice) ?? ''}`}>
                                            <td className="px-4 py-3">
                                                <input type="checkbox"
                                                    checked={isSelected}
                                                    onChange={() => onToggleSelection(invoice.numerKsef)}
                                                    className="rounded" />
                                            </td>
                                            {renderStatus && <td className="px-2 py-3">{renderStatus(invoice)}</td>}
                                            <td className="px-4 py-3 text-foreground/70">{invoice.dataWystawienia}</td>
                                            <td className="px-4 py-3 font-mono text-[12px] text-foreground/60">{invoice.numerKsef}</td>
                                            <td className="px-4 py-3 font-medium text-foreground">{invoice.numerFaktury}</td>
                                            <td className="px-4 py-3 font-mono text-[12px] text-foreground">{invoice.nipKontrahenta}</td>
                                            <td className="px-4 py-3 max-w-[180px] truncate text-foreground">{invoice.nazwaKontrahenta || '—'}</td>
                                            <td className="px-4 py-3 text-right font-semibold text-foreground">
                                                {invoice.kwotaBrutto.toLocaleString('pl-PL', { style: 'currency', currency: invoice.waluta ?? 'PLN' })}
                                            </td>
                                            <td className="px-4 py-3 text-center">
                                                <button
                                                    type="button"
                                                    className="inline-flex items-center justify-center rounded-md p-1.5 text-muted-foreground transition hover:bg-secondary hover:text-foreground disabled:opacity-40"
                                                    onClick={() => onDownloadPdf(invoice)}
                                                    disabled={isDownloading || !canDownload}
                                                    title={canDownload ? 'Pobierz PDF z kodem QR' : 'Brak danych do PDF'}
                                                >
                                                    {isDownloading
                                                        ? <Loader2 className="h-4 w-4 animate-spin" />
                                                        : <FileDown className="h-4 w-4" />}
                                                </button>
                                            </td>
                                        </tr>
                                    );
                                })
                            ) : (
                                <tr>
                                    <td colSpan={renderStatus ? 9 : 8} className="py-12 text-center text-sm text-muted-foreground">
                                        {!isKsefConnected ? 'Połącz się z KSeF, aby wyświetlić faktury' : 'Brak faktur spełniających kryteria'}
                                    </td>
                                </tr>
                            )}
                        </tbody>
                    </table>
                )}
            </div>
        </div>
    );
}
