import React, { useEffect } from 'react';
import { LogOut, X } from 'lucide-react';
import styles from './LogoutConfirmModal.module.css';

export interface LogoutConfirmModalProps {
    isOpen: boolean;
    isLoading?: boolean;
    onClose: () => void;
    onConfirm: () => void;
}

export const LogoutConfirmModal: React.FC<LogoutConfirmModalProps> = ({
    isOpen,
    isLoading = false,
    onClose,
    onConfirm
}) => {
    useEffect(() => {
        if (!isOpen) return;

        const handleKeyDown = (e: KeyboardEvent) => {
            if (e.key === 'Escape' && !isLoading) {
                onClose();
            }
        };

        window.addEventListener('keydown', handleKeyDown);
        return () => window.removeEventListener('keydown', handleKeyDown);
    }, [isOpen, isLoading, onClose]);

    if (!isOpen) return null;

    return (
        <div 
            className={styles.modalBackdrop} 
            onClick={(e) => {
                if (e.target === e.currentTarget && !isLoading) {
                    onClose();
                }
            }}
            role="dialog"
            aria-modal="true"
            aria-labelledby="logout-modal-title"
        >
            <div className={styles.modalCard}>
                <button
                    type="button"
                    className={styles.closeButton}
                    onClick={onClose}
                    disabled={isLoading}
                    aria-label="Đóng"
                >
                    <X size={18} />
                </button>

                <div className={styles.modalHeader}>
                    <div className={styles.iconWrapper}>
                        <LogOut size={20} />
                    </div>
                    <h3 id="logout-modal-title" className={styles.modalTitle}>
                        Xác nhận đăng xuất
                    </h3>
                </div>

                <div className={styles.modalBody}>
                    <p className={styles.modalMessage}>
                        Bạn có chắc chắn muốn đăng xuất khỏi hệ thống?
                    </p>
                </div>

                <div className={styles.modalFooter}>
                    <button
                        type="button"
                        className={styles.btnCancel}
                        onClick={onClose}
                        disabled={isLoading}
                    >
                        Hủy
                    </button>
                    <button
                        type="button"
                        className={styles.btnConfirm}
                        onClick={onConfirm}
                        disabled={isLoading}
                    >
                        {isLoading ? 'Đang đăng xuất...' : 'Đăng xuất'}
                    </button>
                </div>
            </div>
        </div>
    );
};

export default LogoutConfirmModal;
