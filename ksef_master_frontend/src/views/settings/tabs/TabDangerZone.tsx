import type { ChangeEvent } from 'react';
import { Download, Upload, Trash2, AlertTriangle, Info } from 'lucide-react';
import { downloadBlob } from '../../../helpers/fileUtils';
import { useTransientMessage } from '../../../hooks/useTransientMessage';
import { createLocalBackup, restoreLocalBackup } from '../../../services/localBackup';

export default function TabDangerZone() {
    const [info, showInfo] = useTransientMessage(2500);

    function exportBackup() {
        const blob = new Blob([createLocalBackup()], { type: 'application/json' });
        downloadBlob(blob, `ksef-master-backup-${new Date().toISOString().slice(0, 10)}.json`);
    }

    async function importBackup(e: ChangeEvent<HTMLInputElement>) {
        const input = e.target;
        const file = input.files?.[0];
        if (!file) return;

        try {
            restoreLocalBackup(await file.text());
            showInfo('Zaimportowano kopię ustawień. Odśwież stronę, aby zastosować zmiany.');
        } catch {
            alert('Nieprawidłowy plik backupu.');
        } finally {
            input.value = '';
        }
    }

    function clearAll() {
        if (!confirm('Wyczyścić wszystkie dane aplikacji (localStorage)? Tej operacji nie można cofnąć.')) return;
        localStorage.clear();
        showInfo('Wyczyszczono dane. Odśwież stronę.');
    }

    return (
        <div className="space-y-4">
            {info && <div className="rounded-lg border border-accent/20 bg-accent/10 px-4 py-2.5 text-sm text-accent">{info}</div>}

            <div className="ks-card p-5 space-y-4">
                <h3 className="ks-card-title">Kopia zapasowa ustawień</h3>
                <p className="text-[12px] text-muted-foreground">Eksportuj i importuj wszystkie ustawienia aplikacji przechowywane lokalnie w przeglądarce. Kopia zawiera dane sprzedawcy, ustawienia faktur, alerty i konfigurację druku.</p>

                <div className="flex items-start gap-2.5 rounded-lg border border-primary/15 bg-primary/5 px-4 py-3 text-[12px] text-primary">
                    <Info className="mt-0.5 h-4 w-4 shrink-0" />
                    <span>Kopia <strong>nie zawiera</strong> tokenów KSeF ani certyfikatów — są one przechowywane bezpiecznie na serwerze.</span>
                </div>

                <div className="flex flex-wrap gap-2">
                    <button className="inline-flex items-center gap-1.5 rounded-lg border border-border bg-card px-4 py-2 text-sm transition hover:bg-secondary"
                        onClick={exportBackup}>
                        <Download className="h-4 w-4" /> Eksportuj kopię
                    </button>
                    <label className="inline-flex cursor-pointer items-center gap-1.5 rounded-lg border border-border bg-card px-4 py-2 text-sm transition hover:bg-secondary">
                        <Upload className="h-4 w-4" /> Importuj kopię
                        <input type="file" accept="application/json" onChange={importBackup} className="sr-only" />
                    </label>
                </div>
            </div>

            <div className="ks-card border-destructive/20 p-5 space-y-4">
                <div className="flex items-center gap-2">
                    <AlertTriangle className="h-4 w-4 text-destructive" />
                    <h3 className="ks-card-title">Strefa ryzyka</h3>
                </div>
                <p className="text-[12px] text-muted-foreground">
                    Operacje poniżej są <strong className="text-destructive">nieodwracalne</strong>. Wykonaj kopię zapasową przed czyszczeniem danych.
                </p>
                <div className="flex items-start gap-2.5 rounded-lg border border-destructive/20 bg-destructive/5 px-4 py-3 text-[12px] text-destructive">
                    <Trash2 className="mt-0.5 h-4 w-4 shrink-0" />
                    <span>Wyczyszczenie danych usuwa wszystkie ustawienia lokalne, dane sprzedawcy, zapisane faktury i konfigurację alertów. <strong>Konto i dane KSeF pozostają nienaruszone.</strong></span>
                </div>
                <button className="inline-flex items-center gap-1.5 rounded-lg bg-destructive px-4 py-2 text-sm font-semibold text-destructive-foreground transition hover:brightness-110"
                    onClick={clearAll}>
                    <Trash2 className="h-4 w-4" /> Wyczyść wszystkie dane lokalne
                </button>
            </div>
        </div>
    );
}
