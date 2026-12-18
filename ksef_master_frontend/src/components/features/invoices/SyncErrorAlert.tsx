import { AlertTriangle } from 'lucide-react';

export default function SyncErrorAlert({ message }: { message: string | null }) {
    if (!message) return null;

    return (
        <div className="flex items-start gap-2.5 rounded-xl border border-warning/30 bg-warning/10 px-4 py-3 text-sm">
            <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0 text-warning" />
            <div>
                <strong className="font-semibold text-warning-foreground">Błąd synchronizacji</strong>
                <p className="mt-0.5 text-muted-foreground">{message}</p>
            </div>
        </div>
    );
}
