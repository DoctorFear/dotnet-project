import React, { useEffect, useMemo, useState } from 'react';
import { useLocation, useNavigate, useSearchParams } from 'react-router-dom';
import TopBar from '../components/layout/TopBar';
import Header from '../components/layout/Header';
import Navbar from '../components/layout/Navbar';
import Breadcrumb from '../components/common/Breadcrumb';
import BookCover from '../components/common/BookCover';
import BookPagination from '../components/common/BookPagination';
import { useUser } from '../context/UserContext';
import { useMyLibrary } from '../hooks/useMyLibrary';
import { checkLibraryBookAccess } from '../services/libraryService';
import { matchesVietnameseSearch } from '../utils/vietnameseSearch';
import { LibraryBookActions } from '../components/features/member-reviews/LibraryBookActions';
import { RenewRentalModal } from '../components/features/my-library/RenewRentalModal';
import type {
    LibraryBook,
    LibrarySortBy,
    LibrarySubFilter,
} from '../types/library';
import styles from './MyLibraryPage.module.css';

const SUB_FILTER_OPTIONS: Array<{ value: LibrarySubFilter; label: string }> = [
    { value: 'all', label: 'Tất cả' },
    { value: 'reading', label: 'Đang đọc' },
    { value: 'owned', label: 'Sở hữu vĩnh viễn' },
    { value: 'rented', label: 'Đang thuê' },
];

const toTimestamp = (iso: string | null | undefined): number => {
    if (!iso) return 0;
    const ms = new Date(iso).getTime();
    return Number.isNaN(ms) ? 0 : ms;
};

// Trang quản lý Tủ sách cá nhân & Gia hạn thuê E-Book (UC19)
export const MyLibraryPage: React.FC = () => {
    const { isLoggedIn } = useUser();
    const navigate = useNavigate();
    const location = useLocation();
    const [searchParams, setSearchParams] = useSearchParams();

    const [activeTab, setActiveTab] = useState<'active' | 'expired'>('active');
    const [subFilter, setSubFilter] = useState<LibrarySubFilter>('all');
    const [sortBy, setSortBy] = useState<LibrarySortBy>('last_read');
    const [searchQuery, setSearchQuery] = useState<string>('');
    const [page, setPage] = useState<number>(1);
    const [pageSize, setPageSize] = useState<number>(12);
    const [renewBook, setRenewBook] = useState<LibraryBook | null>(null);
    const [accessAlert, setAccessAlert] = useState<string | null>(null);

    const { books: libraryBooks, loading, error, reload } = useMyLibrary();

    // Hỗ trợ mở nhanh hộp thoại gia hạn khi chuyển hướng từ trình đọc hết hạn
    useEffect(() => {
        const renewBookIdParam = searchParams.get('renewBookId');
        if (!renewBookIdParam || libraryBooks.length === 0) return;

        const targetId = Number(renewBookIdParam);
        const found = libraryBooks.find((book) => book.bookId === targetId);
        if (found) {
            setRenewBook(found);
            if (found.isExpired) {
                setActiveTab('expired');
            }
            const nextParams = new URLSearchParams(searchParams);
            nextParams.delete('renewBookId');
            setSearchParams(nextParams, { replace: true });
        }
    }, [libraryBooks, searchParams, setSearchParams]);

    const activeCount = useMemo(
        () => libraryBooks.filter((book) => !book.isExpired).length,
        [libraryBooks]
    );
    const expiredCount = useMemo(
        () => libraryBooks.filter((book) => Boolean(book.isExpired)).length,
        [libraryBooks]
    );

    const filteredAndSortedBooks = useMemo(() => {
        const filtered = libraryBooks.filter((book) => {
            const tabMatches = activeTab === 'active'
                ? !book.isExpired
                : Boolean(book.isExpired);
            if (!tabMatches) return false;

            const searchMatches = matchesVietnameseSearch(
                searchQuery,
                book.title,
                book.author
            );
            if (!searchMatches) return false;

            if (activeTab === 'active') {
                const progress = book.lastReadProgress ?? 0;
                if (subFilter === 'reading') {
                    return progress > 0 && progress < 100;
                }
                if (subFilter === 'owned') {
                    return book.type === 'owned';
                }
                if (subFilter === 'rented') {
                    return book.type === 'rented';
                }
            }

            return true;
        });

        return [...filtered].sort((left, right) => {
            if (sortBy === 'purchased_desc') {
                return toTimestamp(right.purchasedAt) - toTimestamp(left.purchasedAt);
            }

            if (sortBy === 'expiring_soon') {
                if (left.type !== right.type) {
                    return left.type === 'rented' ? -1 : 1;
                }
                if (left.type === 'rented' && right.type === 'rented') {
                    return toTimestamp(left.rentalExpiresAt) - toTimestamp(right.rentalExpiresAt);
                }
                return toTimestamp(right.purchasedAt) - toTimestamp(left.purchasedAt);
            }

            const lastReadDiff = toTimestamp(right.lastReadAt) - toTimestamp(left.lastReadAt);
            if (lastReadDiff !== 0) {
                return lastReadDiff;
            }
            return toTimestamp(right.purchasedAt) - toTimestamp(left.purchasedAt);
        });
    }, [libraryBooks, activeTab, searchQuery, subFilter, sortBy]);

    useEffect(() => {
        setPage(1);
    }, [activeTab, subFilter, searchQuery, sortBy, pageSize]);

    const pagedBooks = useMemo(() => {
        const start = (page - 1) * pageSize;
        return filteredAndSortedBooks.slice(start, start + pageSize);
    }, [filteredAndSortedBooks, page, pageSize]);

    // Xử lý ngoại lệ E1: xác thực lại hạn thuê với server ngay trước khi mở trình đọc
    const handleReadBook = async (book: LibraryBook) => {
        setAccessAlert(null);
        try {
            const access = await checkLibraryBookAccess(book.bookId);
            if (access.hasAccess) {
                navigate(`/reader/${book.id}`, {
                    state: {
                        book: {
                            ...book,
                            lastReadPage: access.lastReadPage,
                        },
                    },
                });
                return;
            }

            setAccessAlert(access.message);
            await reload();
            if (access.isExpired) {
                setActiveTab('expired');
            }
            if (access.book?.canRenew) {
                setRenewBook(access.book);
            }
        } catch (cause) {
            setAccessAlert(
                cause instanceof Error
                    ? cause.message
                    : 'Không thể xác thực quyền đọc sách. Vui lòng thử lại.'
            );
        }
    };

    const renderStatusBadge = (book: LibraryBook) => {
        if (book.type === 'owned') {
            return <span className={styles.badgeOwned}>Sở hữu vĩnh viễn</span>;
        }

        if (book.isExpired) {
            return <span className={styles.badgeExpired}>Đã hết hạn</span>;
        }

        const timeLabel = book.remainingHours > 0 && book.remainingHours < 24
            ? `Còn lại: ${book.remainingHours} giờ`
            : `Còn lại: ${book.remainingDays} ngày`;
        const isExpiringSoon = book.remainingDays <= 3;

        return (
            <span
                className={`${styles.badgeRented} ${
                    isExpiringSoon ? styles.badgeExpiringSoon : ''
                }`}
            >
                {timeLabel}
            </span>
        );
    };

    if (!isLoggedIn) {
        return (
            <div className={styles.pageShell}>
                <TopBar />
                <Header />
                <Navbar />
                <div className={styles.unauthContainer}>
                    <h2 className={styles.unauthTitle}>
                        Vui lòng đăng nhập để xem Tủ sách cá nhân!
                    </h2>
                    <button
                        type="button"
                        className={styles.unauthBtn}
                        onClick={() => navigate('/login', { state: { from: location } })}
                    >
                        Đăng nhập ngay
                    </button>
                </div>
            </div>
        );
    }

    return (
        <div className={styles.pageShell}>
            <TopBar />
            <Header />
            <Navbar />

            <main className={styles.mainContainer}>
                <Breadcrumb
                    items={[
                        { label: 'Trang chủ', link: '/' },
                        { label: 'Tủ sách cá nhân' },
                    ]}
                />

                <div className={styles.panel}>
                    <div className={styles.topHeader}>
                        <h1 className={styles.pageTitle}>Tủ Sách Cá Nhân Của Tôi</h1>
                        <div className={styles.headerControls}>
                            <input
                                type="text"
                                className={styles.searchInput}
                                placeholder="Tìm theo tên sách hoặc tác giả..."
                                value={searchQuery}
                                onChange={(e) => setSearchQuery(e.target.value)}
                            />
                            <select
                                className={styles.sortSelect}
                                aria-label="Sắp xếp tủ sách"
                                value={sortBy}
                                onChange={(e) => setSortBy(e.target.value as LibrarySortBy)}
                            >
                                <option value="last_read">Đọc gần đây nhất</option>
                                <option value="purchased_desc">Mới mua/thuê gần đây</option>
                                <option value="expiring_soon">Sắp hết hạn trước</option>
                            </select>
                        </div>
                    </div>

                    <div className={styles.tabBar}>
                        <button
                            type="button"
                            className={`${styles.tabBtn} ${
                                activeTab === 'active' ? styles.tabBtnActive : ''
                            }`}
                            onClick={() => setActiveTab('active')}
                        >
                            Sở hữu &amp; Đang thuê còn hạn ({activeCount})
                        </button>
                        <button
                            type="button"
                            className={`${styles.tabBtn} ${
                                activeTab === 'expired' ? styles.tabBtnActive : ''
                            }`}
                            onClick={() => setActiveTab('expired')}
                        >
                            Sách hết hạn thuê ({expiredCount})
                        </button>
                    </div>

                    {activeTab === 'active' && (
                        <div className={styles.subFilterBar}>
                            {SUB_FILTER_OPTIONS.map((option) => (
                                <button
                                    key={option.value}
                                    type="button"
                                    className={`${styles.filterPill} ${
                                        subFilter === option.value ? styles.filterPillActive : ''
                                    }`}
                                    onClick={() => setSubFilter(option.value)}
                                >
                                    {option.label}
                                </button>
                            ))}
                        </div>
                    )}

                    {accessAlert && (
                        <div className={styles.alertBanner} role="alert">
                            <span>{accessAlert}</span>
                            <button
                                type="button"
                                className={styles.alertClose}
                                onClick={() => setAccessAlert(null)}
                                aria-label="Đóng thông báo"
                            >
                                ✕
                            </button>
                        </div>
                    )}

                    {loading && (
                        <p className={styles.loadingText} role="status">
                            Đang tải tủ sách...
                        </p>
                    )}
                    {error && (
                        <p className={styles.errorText} role="alert">
                            {error}
                        </p>
                    )}

                    {!loading && !error && libraryBooks.length === 0 ? (
                        <div className={styles.emptyLibraryBox}>
                            <h2 className={styles.emptyLibraryTitle}>
                                Tủ sách cá nhân của bạn hiện đang trống!
                            </h2>
                            <p className={styles.emptyLibraryDesc}>
                                Hãy chọn mua hoặc thuê E-Book yêu thích để bắt đầu đọc ngay trên hệ thống.
                            </p>
                            <button
                                type="button"
                                className={styles.exploreBtn}
                                onClick={() => navigate('/')}
                            >
                                Khám phá kho E-Book ngay
                            </button>
                        </div>
                    ) : !loading ? (
                        <>
                            <div className={styles.booksGrid}>
                                {pagedBooks.length > 0 ? (
                                    pagedBooks.map((book) => {
                                        const progress = book.lastReadProgress ?? 0;
                                        return (
                                            <div key={book.id} className={styles.bookCard}>
                                                <div className={styles.coverWrap}>
                                                    <BookCover
                                                        src={book.coverImg}
                                                        title={book.title}
                                                        className={styles.coverImg}
                                                    />
                                                </div>

                                                <div className={styles.badgeRow}>
                                                    {renderStatusBadge(book)}
                                                </div>

                                                <h4 className={styles.bookTitle}>{book.title}</h4>
                                                <span className={styles.bookAuthor}>
                                                    {book.author}
                                                </span>

                                                <div className={styles.progressSection}>
                                                    <div className={styles.progressHeader}>
                                                        <span>
                                                            {book.lastReadPage > 0 && book.totalPages > 0
                                                                ? `Trang ${book.lastReadPage}/${book.totalPages}`
                                                                : 'Tiến trình đọc:'}
                                                        </span>
                                                        <strong>{progress}%</strong>
                                                    </div>
                                                    <div className={styles.progressTrack}>
                                                        <div
                                                            className={styles.progressFill}
                                                            style={{ width: `${progress}%` }}
                                                        />
                                                    </div>
                                                </div>

                                                <LibraryBookActions
                                                    isExpired={Boolean(book.isExpired)}
                                                    isRented={book.type === 'rented'}
                                                    onRead={() => void handleReadBook(book)}
                                                    onRenew={() => setRenewBook(book)}
                                                    onReview={() =>
                                                        navigate(
                                                            `/my-reviews?bookId=${encodeURIComponent(book.id)}`
                                                        )
                                                    }
                                                />

                                                {!book.isExpired && book.type === 'rented' && (
                                                    <button
                                                        type="button"
                                                        className={styles.earlyRenewBtn}
                                                        onClick={() => setRenewBook(book)}
                                                    >
                                                        Gia hạn thuê
                                                    </button>
                                                )}
                                            </div>
                                        );
                                    })
                                ) : (
                                    <div className={styles.emptyFilterCell}>
                                        Không tìm thấy cuốn sách nào phù hợp với bộ lọc hiện tại.
                                    </div>
                                )}
                            </div>

                            {filteredAndSortedBooks.length > 0 && (
                                <div className={styles.paginationWrap}>
                                    <BookPagination
                                        page={page}
                                        pageSize={pageSize}
                                        totalCount={filteredAndSortedBooks.length}
                                        itemLabel="cuốn"
                                        onPageChange={setPage}
                                        onPageSizeChange={setPageSize}
                                    />
                                </div>
                            )}
                        </>
                    ) : null}
                </div>
            </main>

            <RenewRentalModal
                isOpen={renewBook !== null}
                book={renewBook}
                onClose={() => setRenewBook(null)}
            />
        </div>
    );
};

export default MyLibraryPage;
