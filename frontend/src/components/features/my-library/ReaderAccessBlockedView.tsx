import React, { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { Lock, Loader2 } from 'lucide-react';
import TopBar from '../../layout/TopBar';
import Header from '../../layout/Header';
import Navbar from '../../layout/Navbar';
import type { LibraryBook } from '../../../types/library';
import { RenewRentalModal } from './RenewRentalModal';
import styles from './ReaderAccessBlockedView.module.css';

interface ReaderAccessBlockedViewProps {
    isChecking: boolean;
    message: string | null;
    book: LibraryBook | null;
}

// Màn hình kiểm tra quyền đọc hoặc chặn truy cập khi gói thuê E-Book hết hạn/không hợp lệ
export const ReaderAccessBlockedView: React.FC<ReaderAccessBlockedViewProps> = ({
    isChecking,
    message,
    book,
}) => {
    const navigate = useNavigate();
    const [renewOpen, setRenewOpen] = useState(false);

    return (
        <div className={styles.pageShell}>
            <TopBar />
            <Header />
            <Navbar />

            <main className={styles.contentWrap}>
                <div className={styles.card}>
                    <div className={styles.iconBox}>
                        {isChecking ? <Loader2 size={24} /> : <Lock size={24} />}
                    </div>

                    <h1 className={styles.title}>
                        {isChecking
                            ? 'Đang kiểm tra quyền đọc sách...'
                            : 'Không thể mở trình đọc E-Book'}
                    </h1>

                    <p className={styles.message}>
                        {isChecking
                            ? 'Hệ thống đang xác thực gói sở hữu hoặc thời hạn thuê từ máy chủ.'
                            : message ?? 'Bạn chưa có quyền truy cập hợp lệ cho cuốn sách này.'}
                    </p>

                    {!isChecking && (
                        <div className={styles.actions}>
                            {book?.canRenew && (
                                <button
                                    type="button"
                                    className={styles.primaryBtn}
                                    onClick={() => setRenewOpen(true)}
                                >
                                    Gia hạn thuê ngay
                                </button>
                            )}
                            <button
                                type="button"
                                className={styles.secondaryBtn}
                                onClick={() => navigate('/my-library')}
                            >
                                Quay lại Tủ sách cá nhân
                            </button>
                        </div>
                    )}
                </div>
            </main>

            <RenewRentalModal
                isOpen={renewOpen}
                book={book}
                onClose={() => setRenewOpen(false)}
            />
        </div>
    );
};
