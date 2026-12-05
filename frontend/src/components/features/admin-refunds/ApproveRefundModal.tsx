import React, { useEffect } from 'react';
import { CheckCircle, X, XCircle } from 'lucide-react';
import styles from './AdminRefund.module.css';

interface ApproveRefundModalProps {
    orderId: number | null;
    mode?: 'approve' | 'reject';
    isSubmitting: boolean;
    onConfirm: () => void;
    onCancel: () => void;
}

export const ApproveRefundModal: React.FC<ApproveRefundModalProps> = ({
    orderId,
    mode = 'approve',
    isSubmitting,
    onConfirm,
    onCancel,
}) => {
    useEffect(() => {
        if (orderId === null) return;

        const handleKeyDown = (e: KeyboardEvent) => {
            if (e.key === 'Escape' && !isSubmitting) {
                onCancel();
            }
        };

        window.addEventListener('keydown', handleKeyDown);
        return () => window.removeEventListener('keydown', handleKeyDown);
    }, [orderId, isSubmitting, onCancel]);

    if (orderId === null) return null;

    return (
        <div
            className={styles.modalBackdrop}
            role="dialog"
            aria-modal="true"
            aria-labelledby="approve-refund-modal-title"
            onClick={onCancel}
        >
            <div className={styles.modalDialog} onClick={(e) => e.stopPropagation()}>
                <div className={styles.modalHeader}>
                    <div className={styles.modalTitleGroup}>
                        <span className={styles.modalIconWrap} style={mode === 'reject' ? { background: '#fee2e2', color: '#dc2626' } : undefined}>
                            {mode === 'reject' ? <XCircle size={20} /> : <CheckCircle size={20} />}
                        </span>
                        <h3 id="approve-refund-modal-title" className={styles.modalTitle}>
                            {mode === 'reject' ? 'Xác nhận không hoàn trả sản phẩm' : 'Xác nhận duyệt hoàn trả'}
                        </h3>
                    </div>
                    <button
                        type="button"
                        className={styles.modalCloseBtn}
                        onClick={onCancel}
                        disabled={isSubmitting}
                        aria-label="Đóng"
                    >
                        <X size={18} />
                    </button>
                </div>

                <div className={styles.modalBody}>
                    {mode === 'reject' ? (
                        <>
                            <p>
                                Bạn có chắc chắn muốn từ chối hoàn trả (không hoàn trả sản phẩm) cho đơn hàng{' '}
                                <strong>#{orderId}</strong>?
                            </p>
                            <p className={styles.modalSubtext}>
                                Đơn hàng sẽ được chuyển lại trạng thái Hoàn thành và không thực hiện thu hồi/hoàn tiền.
                            </p>
                        </>
                    ) : (
                        <>
                            <p>
                                Bạn có chắc chắn muốn duyệt yêu cầu hoàn trả cho đơn hàng{' '}
                                <strong>#{orderId}</strong>?
                            </p>
                            <p className={styles.modalSubtext}>
                                Sau khi duyệt, đơn chuyển sang chờ điều phối Shipper thu hồi. Kho và hoàn tiền chỉ được xử lý khi thu hồi thành công.
                            </p>
                        </>
                    )}
                </div>

                <div className={styles.modalFooter}>
                    <button
                        type="button"
                        className={styles.btnModalCancel}
                        onClick={onCancel}
                        disabled={isSubmitting}
                    >
                        Hủy
                    </button>
                    <button
                        type="button"
                        className={styles.btnModalConfirm}
                        style={mode === 'reject' ? { background: '#dc2626' } : undefined}
                        onClick={onConfirm}
                        disabled={isSubmitting}
                    >
                        {isSubmitting
                            ? 'Đang xử lý...'
                            : mode === 'reject'
                            ? 'Xác nhận không hoàn trả'
                            : 'Xác nhận duyệt'}
                    </button>
                </div>
            </div>
        </div>
    );
};

export default ApproveRefundModal;