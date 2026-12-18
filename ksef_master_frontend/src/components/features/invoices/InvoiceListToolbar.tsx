import { Loader2 } from 'lucide-react';
import PrimaryButton from '../../ui/PrimaryButton';

const PAGE_SIZES = [10, 25, 50, 100];

interface InvoiceListToolbarProps {
    selectedCount: number;
    total: number;
    isRefreshing: boolean;
    pageSize: number;
    onPageSizeChange: (pageSize: number) => void;
    isKsefConnected: boolean;
    isSyncing: boolean;
    onSync: () => void;
}

export default function InvoiceListToolbar({
    selectedCount,
    total,
    isRefreshing,
    pageSize,
    onPageSizeChange,
    isKsefConnected,
    isSyncing,
    onSync,
}: InvoiceListToolbarProps) {
    return (
        <div className="flex flex-wrap items-center justify-between gap-3">
            <div className="flex items-center gap-3">
                {selectedCount > 0 && (
                    <span className="text-sm text-muted-foreground">Zaznaczono: {selectedCount}</span>
                )}
                <div className="flex items-center gap-2 text-sm text-muted-foreground">
                    {isRefreshing && <Loader2 className="h-3.5 w-3.5 animate-spin" />}
                    <span>Wyników: {total}</span>
                </div>
            </div>
            <div className="flex items-center gap-2">
                <label htmlFor="invoice-page-size" className="text-sm text-muted-foreground">Na stronę:</label>
                <select
                    id="invoice-page-size"
                    value={pageSize}
                    onChange={(e) => onPageSizeChange(Number(e.target.value))}
                    className="h-9 rounded-lg border border-border bg-card px-2 text-sm"
                >
                    {PAGE_SIZES.map(size => <option key={size} value={size}>{size}</option>)}
                </select>
                <PrimaryButton onClick={onSync} disabled={!isKsefConnected || isSyncing}>
                    {isSyncing ? <><Loader2 className="h-4 w-4 animate-spin" />Synchronizacja...</> : 'Synchronizuj z KSeF'}
                </PrimaryButton>
            </div>
        </div>
    );
}
