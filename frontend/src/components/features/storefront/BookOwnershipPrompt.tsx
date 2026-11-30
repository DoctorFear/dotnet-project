import React, { useEffect, useRef } from 'react';
import { X } from 'lucide-react';
import styles from './WishlistLoginPrompt.module.css';

interface AlreadyOwnedPromptProps {
    isOpen: boolean;
    onClose: () => void;
    onReadNow: () => void;
}

// Cảnh báo người dùng đã sở hữu bản E-Book vĩnh viễn (Luồng rẽ nhánh A2)
export const AlreadyOwnedPrompt: React.FC<AlreadyOwnedPromptProps> = ({
    isOpen,
    onClose,
    onReadNow,
}) => {
    const ref = useRef<HTMLDialogElement>(null);

    useEffect(() => {
        const dialog = ref.current;
        if (isOpen) {
            dialog?.showModal();
        } else {
            dialog?.close();
        }
    }, [isOpen]);

    if (!isOpen) return null;

    return (
        <dialog
            ref={ref}
            className={styles.dialog}
            onCancel={(e) => {
                e.preventDefault();
                onClose();
            }}
            aria-labelledby="owned-prompt-title"
        >
            <button type="button" title="Đóng" className={styles.close} onClick={onClose}>
                <X size={18} />
            </button>
            <h2 id="owned-prompt-title" style={{ fontSize: '18px', fontWeight: 700, margin: 0, paddingRight: '20px' }}>
                Bạn đã sở hữu ấn bản này
            </h2>
            <p style={{ marginTop: '12px', fontSize: '14px', lineHeight: '1.6', color: '#4b5563' }}>
                Bạn đã sở hữu ấn bản E-Book này trong Tủ sách cá nhân. Bạn có muốn mở sách đọc ngay không?
            </p>
            <div className={styles.actions}>
                <button type="button" onClick={onClose}>
                    Đóng
                </button>
                <button type="button" onClick={onReadNow}>
                    Đọc sách ngay
                </button>
            </div>
        </dialog>
    );
};

interface RentalExtendPromptProps {
    isOpen: boolean;
    currentExpiry: string | null;
    onClose: () => void;
    onConfirm: () => void;
}

// Thông báo cộng dồn thời hạn thuê khi đang có gói thuê còn hiệu lực (Luồng rẽ nhánh A3)
export const RentalExtendPrompt: React.FC<RentalExtendPromptProps> = ({
    isOpen,
    currentExpiry,
    onClose,
    onConfirm,
}) => {
    const ref = useRef<HTMLDialogElement>(null);

    useEffect(() => {
        const dialog = ref.current;
        if (isOpen) {
            dialog?.showModal();
        } else {
            dialog?.close();
        }
    }, [isOpen]);

    if (!isOpen) return null;

    const formattedExpiry = currentExpiry
        ? new Date(currentExpiry).toLocaleString('vi-VN', {
              day: '2-digit',
              month: '2-digit',
              year: 'numeric',
              hour: '2-digit',
              minute: '2-digit',
          })
        : 'Không xác định';

    return (
        <dialog
            ref={ref}
            className={styles.dialog}
            onCancel={(e) => {
                e.preventDefault();
                onClose();
            }}
            aria-labelledby="rental-extend-title"
        >
            <button type="button" title="Đóng" className={styles.close} onClick={onClose}>
                <X size={18} />
            </button>
            <h2 id="rental-extend-title" style={{ fontSize: '18px', fontWeight: 700, margin: 0, paddingRight: '20px' }}>
                Xác nhận gia hạn gói thuê E-Book
            </h2>
            <p style={{ marginTop: '12px', fontSize: '14px', lineHeight: '1.6', color: '#4b5563' }}>
                Cuốn sách này của bạn hiện đang còn thời hạn thuê (Hạn hiện tại:{' '}
                <strong>{formattedExpiry}</strong>). Gói thuê mới sẽ được cộng dồn tiếp nối vào ngày
                hết hạn hiện hữu. Bạn có muốn tiếp tục thanh toán không?
            </p>
            <div className={styles.actions}>
                <button type="button" onClick={onClose}>
                    Hủy
                </button>
                <button type="button" onClick={onConfirm}>
                    Tiếp tục thanh toán
                </button>
            </div>
        </dialog>
    );
};
