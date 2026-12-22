import type { ButtonHTMLAttributes, PropsWithChildren } from 'react';

export default function PrimaryButton({
    children,
    className = '',
    ...rest
}: PropsWithChildren<ButtonHTMLAttributes<HTMLButtonElement>>) {
    return (
        <button
            className={`inline-flex h-9 items-center gap-1.5 rounded-lg bg-accent px-4 text-sm font-semibold text-accent-foreground shadow-[var(--shadow-cta)] transition hover:brightness-110 disabled:opacity-40 disabled:cursor-not-allowed ${className}`}
            {...rest}
        >
            {children}
        </button>
    );
}
