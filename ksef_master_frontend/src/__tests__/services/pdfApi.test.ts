import { AxiosError, type AxiosResponse } from 'axios';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { downloadBlob } from '../../helpers/fileUtils';
import { ksefHttpClientLong } from '../../services/apiClient';
import { downloadInvoicePdf } from '../../services/ksef/pdfApi';
import type { GeneratePdfRequest } from '../../types/invoice';

vi.mock('../../helpers/fileUtils', () => ({ downloadBlob: vi.fn() }));

const request: GeneratePdfRequest = { source: 'local', invoiceNumber: 'FV/1' };

function mockFailure(status: number, body: string) {
    const response = { status, data: { text: () => Promise.resolve(body) } } as AxiosResponse;
    vi.spyOn(ksefHttpClientLong, 'post').mockRejectedValue(
        new AxiosError('failed', undefined, undefined, undefined, response)
    );
}

describe('downloadInvoicePdf', () => {
    beforeEach(() => vi.mocked(downloadBlob).mockClear());
    afterEach(() => vi.restoreAllMocks());

    it.each([
        ['attachment; filename="FV-1.pdf"', 'FV-1.pdf'],
        ['attachment; filename=FV-1.pdf; filename*=UTF-8\'\'FV-1.pdf', 'FV-1.pdf'],
        [undefined, 'faktura.pdf'],
    ])('saves the file named by %s', async (contentDisposition, expectedName) => {
        const data = new Blob(['pdf']);
        const post = vi.spyOn(ksefHttpClientLong, 'post').mockResolvedValue({
            data,
            headers: { 'content-disposition': contentDisposition },
        });

        await downloadInvoicePdf(request);

        expect(post).toHaveBeenCalledWith('/invoice/pdf', request, { responseType: 'blob' });
        expect(downloadBlob).toHaveBeenCalledWith(data, expectedName);
    });

    it.each([
        [400, '{"error":"Hash faktury jest wymagany"}', 'Hash faktury jest wymagany'],
        [400, '{}', 'Nie udało się wygenerować PDF'],
        [502, '<html></html>', 'Błąd pobierania PDF'],
        [401, '', 'Sesja wygasła. Zaloguj się ponownie.'],
    ])('reports a %i response in Polish', async (status, body, expectedMessage) => {
        mockFailure(status, body);

        await expect(downloadInvoicePdf(request)).rejects.toThrow(expectedMessage);
        expect(downloadBlob).not.toHaveBeenCalled();
    });
});
