import { useState } from 'react';

const DEFAULT_PAGE_SIZE = 25;

export function usePagination<T>(items: T[]) {
    const [requestedPage, setPage] = useState(1);
    const [pageSize, setPageSize] = useState(DEFAULT_PAGE_SIZE);

    const total = items.length;
    const totalPages = Math.max(1, Math.ceil(total / pageSize));
    const page = Math.min(requestedPage, totalPages);

    return {
        page,
        pageSize,
        total,
        totalPages,
        pageItems: items.slice((page - 1) * pageSize, page * pageSize),
        setPage,
        changePageSize: (size: number) => {
            setPageSize(size);
            setPage(1);
        },
    };
}
