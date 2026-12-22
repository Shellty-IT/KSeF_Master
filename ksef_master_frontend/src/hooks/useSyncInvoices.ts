import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { syncInvoices } from '../services/ksef/invoiceApi';

interface UseSyncInvoicesOptions {
    queryKey: string[];
}

export function useSyncInvoices({ queryKey }: UseSyncInvoicesOptions) {
    const queryClient = useQueryClient();
    const [syncError, setSyncError] = useState<string | null>(null);

    const mutation = useMutation({
        mutationFn: syncInvoices,
        onSuccess: (result) => {
            queryClient.invalidateQueries({ queryKey });
            if (!result.success) {
                setSyncError(result.error ?? 'Błąd synchronizacji');
            } else if (result.data?.hasMore) {
                setSyncError('KSeF ma więcej faktur, niż pozwolił teraz pobrać. Zsynchronizuj ponownie później.');
            } else {
                setSyncError(null);
            }
        },
        onError: (err: Error) => {
            setSyncError(err.message ?? 'Błąd synchronizacji');
        },
    });

    return {
        sync: () => mutation.mutate(),
        isSyncing: mutation.isPending,
        syncError,
    };
}