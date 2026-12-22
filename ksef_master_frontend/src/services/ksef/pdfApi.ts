import { AxiosError } from 'axios';
import { ksefHttpClientLong } from '../apiClient';
import { downloadBlob } from '../../helpers/fileUtils';
import type { GeneratePdfRequest } from '../../types/invoice';

const DEFAULT_FILE_NAME = 'faktura.pdf';

export async function downloadInvoicePdf(request: GeneratePdfRequest): Promise<void> {
    try {
        const response = await ksefHttpClientLong.post<Blob>('/invoice/pdf', request, { responseType: 'blob' });
        downloadBlob(response.data, readFileName(response.headers['content-disposition']));
    } catch (error) {
        if (error instanceof AxiosError && error.response) {
            throw new Error(await readErrorMessage(error.response.status, error.response.data));
        }
        throw error;
    }
}

function readFileName(contentDisposition: string | undefined): string {
    const match = contentDisposition?.match(/filename[^;=\n]*=((['"]).*?\2|[^;\n]*)/);
    return match?.[1]?.replace(/['"]/g, '') || DEFAULT_FILE_NAME;
}

async function readErrorMessage(status: number, body: Blob): Promise<string> {
    if (status === 401) return 'Sesja wygasła. Zaloguj się ponownie.';

    try {
        const { error } = JSON.parse(await body.text());
        return error || 'Nie udało się wygenerować PDF';
    } catch {
        return 'Błąd pobierania PDF';
    }
}
