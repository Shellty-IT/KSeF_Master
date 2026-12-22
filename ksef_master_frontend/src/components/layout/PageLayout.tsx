import type { ReactNode } from 'react';
import SideNav from './SideNav';
import TopBar from './TopBar';

interface Props {
    children: ReactNode;
    contentClassName?: string;
}

export default function PageLayout({ children, contentClassName = 'max-w-7xl space-y-6 p-8' }: Props) {
    return (
        <div className="flex h-screen overflow-hidden bg-background">
            <SideNav />
            <main className="flex flex-1 flex-col overflow-hidden">
                <TopBar />
                <div className="flex-1 overflow-y-auto">
                    <div className={`mx-auto ${contentClassName}`}>{children}</div>
                </div>
            </main>
        </div>
    );
}
