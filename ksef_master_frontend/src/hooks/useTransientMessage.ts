import { useCallback, useEffect, useRef, useState } from 'react';

export function useTransientMessage(durationMs: number) {
    const [message, setMessage] = useState<string | null>(null);
    const timer = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);

    useEffect(() => () => clearTimeout(timer.current), []);

    const showMessage = useCallback((text: string) => {
        clearTimeout(timer.current);
        setMessage(text);
        timer.current = setTimeout(() => setMessage(null), durationMs);
    }, [durationMs]);

    return [message, showMessage] as const;
}
