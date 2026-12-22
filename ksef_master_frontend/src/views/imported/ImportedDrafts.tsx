import PageLayout from '../../components/layout/PageLayout';
import { useDraftActions } from './useDraftActions';
import DraftsTable from './DraftsTable';
import DraftPreviewModal from './DraftPreviewModal';
import RejectDraftModal from './RejectDraftModal';

export default function ImportedDrafts() {
    const s = useDraftActions();

    return (
        <>
            <PageLayout>
                <header>
                    <h1 className="text-2xl font-bold tracking-tight text-foreground">Importowane ze SmartQuote</h1>
                    <p className="mt-1 text-sm text-muted-foreground">Szkice faktur przesłane z systemu SmartQuote AI</p>
                </header>

                <DraftsTable
                    drafts={s.pagination.pageItems}
                    isLoading={s.isLoading}
                    isFetching={s.isFetching}
                    error={s.error}
                    statusFilter={s.statusFilter}
                    setStatusFilter={s.setStatusFilter}
                    pageSize={s.pagination.pageSize}
                    setPage={s.pagination.setPage}
                    onPageSizeChange={s.pagination.changePageSize}
                    total={s.pagination.total}
                    totalPages={s.pagination.totalPages}
                    page={s.pagination.page}
                    isApprovePending={s.isApprovePending}
                    isRejectPending={s.isRejectPending}
                    onRefetch={s.refetch}
                    onSelectDraft={s.setSelectedDraft}
                    onApproveAndEdit={s.handleApproveAndEdit}
                    onOpenRejectModal={s.handleOpenRejectModal}
                />
            </PageLayout>

            {s.selectedDraft && (
                <DraftPreviewModal
                    draft={s.selectedDraft}
                    onClose={() => s.setSelectedDraft(null)}
                />
            )}

            {s.rejectModalOpen && (
                <RejectDraftModal
                    rejectReason={s.rejectReason}
                    setRejectReason={s.setRejectReason}
                    onConfirm={s.handleConfirmReject}
                    onClose={() => s.setRejectModalOpen(false)}
                    isPending={s.isRejectPending}
                />
            )}
        </>
    );
}
