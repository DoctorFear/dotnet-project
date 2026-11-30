import React, { useEffect, useMemo, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { X } from 'lucide-react';
import BookCover from '../../common/BookCover';
import type { LibraryBook } from '../../../types/library';
import styles from './RenewRentalModal.module.css';

interface RenewRentalModalProps {
    isOpen: boolean;
    book: LibraryBook | null;
    onClose: () => void;
}

interface RentalPackageOption {
    duration: 1 | 2 | 3;
    label: string;
    subLabel: string;
    price: number;
}

const formatCurrency = (value: number): string => {
    return `${value.toLocaleString('vi-VN')} đ`;
};

const formatDateTime = (isoDate: string | null): string => {
    if (!isoDate) return 'Không xác định';
    const parsed = new Date(isoDate);
    if (Number.isNaN(parsed.getTime())) return 'Không xác định';
    return parsed.toLocaleString('vi-VN', {
        day: '2-digit',
        month: '2-digit',
        year: 'numeric',
        hour: '2-digit',
        minute: '2-digit',
    });
};

// Hộp thoại chọn gói gia hạn thời gian thuê E-Book và chuyển thẳng sang thanh toán (BR02, BR03)
export const RenewRentalModal: React.FC<RenewRentalModalProps> = ({
    isOpen,
    book,
    onClose,
}) => {
    const navigate = useNavigate();

    const rentalOptions = useMemo<RentalPackageOption[]>(() => {
        if (!book) return [];
        const candidates: RentalPackageOption[] = [
            {
                duration: 1,
                label: 'Gói thuê 1 Tuần',
                subLabel: 'Cộng thêm 7 ngày đọc liên tục',
                price: book.weeklyRentalPrice,
            },
            {
                duration: 2,
                label: 'Gói thuê 1 Tháng',
                subLabel: 'Cộng thêm 30 ngày đọc liên tục',
                price: book.monthlyRentalPrice,
            },
            {
                duration: 3,
                label: 'Gói thuê 1 Năm',
                subLabel: 'Cộng thêm 365 ngày đọc liên tục',
                price: book.yearlyRentalPrice,
            },
        ];
        return candidates.filter((option) => option.price > 0);
    }, [book]);

    const [selectedDuration, setSelectedDuration] = useState<1 | 2 | 3>(1);

    useEffect(() => {
        if (rentalOptions.length > 0) {
            setSelectedDuration(rentalOptions[0].duration);
        }
    }, [rentalOptions, book?.bookId]);

    useEffect(() => {
        if (!isOpen) return;
        const handleKeyDown = (event: KeyboardEvent) => {
            if (event.key === 'Escape') {
                onClose();
            }
        };
        window.addEventListener('keydown', handleKeyDown);
        return () => window.removeEventListener('keydown', handleKeyDown);
    }, [isOpen, onClose]);

    if (!isOpen || !book) {
        return null;
    }

    const selectedOption =
        rentalOptions.find((option) => option.duration === selectedDuration) ??
        rentalOptions[0] ??
        null;
    const isEligible = book.canRenew && rentalOptions.length > 0 && selectedOption !== null;

    const handleConfirmRenewal = () => {
        if (!isEligible || !selectedOption) return;
        onClose();
        navigate('/checkout', {
            state: {
                selectedItems: [
                    {
                        cartItemId: 0,
                        bookId: book.bookId,
                        title: book.title,
                        coverImg: book.coverImg,
                        quantity: 1,
                        unitPrice: selectedOption.price,
                        purchaseType: 2,
                        rentalDuration: selectedOption.duration,
                    },
                ],
            },
        });
    };

    return (
        <div
            className={styles.overlay}
            onClick={onClose}
            role="dialog"
            aria-modal="true"
            aria-labelledby="renew-modal-title"
        >
            <div className={styles.modal} onClick={(event) => event.stopPropagation()}>
                <div className={styles.header}>
                    <h2 id="renew-modal-title" className={styles.title}>
                        Gia hạn gói thuê E-Book
                    </h2>
                    <button
                        type="button"
                        className={styles.closeBtn}
                        onClick={onClose}
                        aria-label="Đóng hộp thoại gia hạn"
                    >
                        <X size={18} />
                    </button>
                </div>

                <div className={styles.body}>
                    <div className={styles.bookPreview}>
                        <BookCover
                            src={book.coverImg}
                            title={book.title}
                            className={styles.cover}
                        />
                        <div className={styles.bookMeta}>
                            <h3 className={styles.bookTitle}>{book.title}</h3>
                            <span className={styles.bookAuthor}>{book.author}</span>
                            {book.rentalExpiresAt && (
                                <span className={styles.expiryMeta}>
                                    {book.isExpired
                                        ? `Đã hết hạn lúc: ${formatDateTime(book.rentalExpiresAt)}`
                                        : `Hạn hiện tại: ${formatDateTime(book.rentalExpiresAt)}`}
                                </span>
                            )}
                        </div>
                    </div>

                    {!book.isExpired && book.rentalExpiresAt && (
                        <div className={styles.stackingNotice}>
                            Thời hạn gói thuê mới sẽ được cộng dồn nối tiếp từ hạn đọc hiện tại của bạn.
                        </div>
                    )}

                    {!book.canRenew || rentalOptions.length === 0 ? (
                        <div className={styles.blockedNotice}>
                            {book.renewBlockedReason ??
                                'Sách hiện không có gói gia hạn thuê khả dụng.'}
                        </div>
                    ) : (
                        <div>
                            <span className={styles.optionsLabel}>Chọn gói gia hạn:</span>
                            <div className={styles.optionsList}>
                                {rentalOptions.map((option) => {
                                    const isSelected = option.duration === selectedOption?.duration;
                                    return (
                                        <button
                                            key={option.duration}
                                            type="button"
                                            className={`${styles.optionCard} ${
                                                isSelected ? styles.optionCardSelected : ''
                                            }`}
                                            onClick={() => setSelectedDuration(option.duration)}
                                        >
                                            <div className={styles.optionLeft}>
                                                <span className={styles.optionTitle}>
                                                    {option.label}
                                                </span>
                                                <span className={styles.optionSub}>
                                                    {option.subLabel}
                                                </span>
                                            </div>
                                            <span className={styles.optionPrice}>
                                                {formatCurrency(option.price)}
                                            </span>
                                        </button>
                                    );
                                })}
                            </div>
                        </div>
                    )}
                </div>

                <div className={styles.footer}>
                    <button type="button" className={styles.cancelBtn} onClick={onClose}>
                        Hủy
                    </button>
                    <button
                        type="button"
                        className={styles.confirmBtn}
                        disabled={!isEligible}
                        onClick={handleConfirmRenewal}
                    >
                        Xác nhận gia hạn
                    </button>
                </div>
            </div>
        </div>
    );
};
