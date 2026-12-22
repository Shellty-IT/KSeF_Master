import { useMemo } from 'react';
import { formatVatRate, sumTotals, type Totals } from '../../../helpers/vat';
import type { InvoiceLineDraft } from '../types';

export function useInvoiceTotals(lines: InvoiceLineDraft[]): Totals {
    return useMemo(() => sumTotals(lines, formatVatRate), [lines]);
}
