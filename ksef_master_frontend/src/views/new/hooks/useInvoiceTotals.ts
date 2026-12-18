import { useMemo } from 'react';
import { sumTotals, type Totals, type VatRate } from '../../../helpers/vat';
import type { InvoiceLineDraft } from '../types';

function formatRate(rate: VatRate): string {
    return typeof rate === 'number' ? `${rate}%` : rate;
}

export function useInvoiceTotals(lines: InvoiceLineDraft[]): Totals {
    return useMemo(() => sumTotals(lines, formatRate), [lines]);
}
