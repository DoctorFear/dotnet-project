import React, { useMemo, useState } from 'react';
import {
    AlertTriangle,
    SlidersHorizontal,
    History,
    Plus,
    CheckCircle2,
    Search,
} from 'lucide-react';
import type {
    StockAlertDto,
    StockMovementDto,
    SimpleBookOption,
} from '../../../types/warehouse';
import BookPagination from '../../common/BookPagination';
import styles from '../../../pages/WarehouseLogisticsPage.module.css';

interface StockAlertMovementSectionProps {
    alerts: StockAlertDto[];
    books: SimpleBookOption[];
    movements: StockMovementDto[];
    lowStockThreshold: number;
    movementTypeFilter: string;
    handleFilterMovements: (typeVal: string) => Promise<void>;
    handleResolveAlert: (alertId: number) => Promise<void>;
    openCreatePoModal: (prefillBookId?: number) => void;
}

type SubTabKey = 'alerts' | 'stock' | 'movements';
type AlertStatusFilter = 'all' | 'OutOfStock' | 'LowStock';
type AlertSortKey = 'newest' | 'stock_asc' | 'title_asc';
type StockStatusFilter = 'all' | 'out' | 'low' | 'ok';
type StockSortKey = 'stock_asc' | 'stock_desc' | 'id_asc' | 'title_asc';
type MovementSortKey = 'newest' | 'oldest' | 'change_desc';

// Chuẩn hóa chuỗi tìm kiếm tiếng Việt không dấu
const normalizeText = (value: string): string =>
    value
        .toLowerCase()
        .normalize('NFD')
        .replace(/[\u0300-\u036f]/g, '')
        .replace(/đ/g, 'd');

export const StockAlertToolbar: React.FC<
    Pick<StockAlertMovementSectionProps, 'lowStockThreshold'>
> = ({ lowStockThreshold }) => (
    <div className={styles.toolbar}>
        <div className={styles.toolbarLeft}>
            <span className={styles.codeChip}>
                Ngưỡng cảnh báo tối thiểu: ≤ {lowStockThreshold} cuốn
            </span>
        </div>
    </div>
);

export const StockAlertMovementSection: React.FC<StockAlertMovementSectionProps> = ({
    alerts,
    books,
    movements,
    lowStockThreshold,
    movementTypeFilter,
    handleFilterMovements,
    handleResolveAlert,
    openCreatePoModal,
}) => {
    const [subTab, setSubTab] = useState<SubTabKey>('alerts');

    // Trạng thái tìm kiếm, lọc, sắp xếp và phân trang cho tab Cảnh báo chưa xử lý
    const [alertQuery, setAlertQuery] = useState('');
    const [alertFilter, setAlertFilter] = useState<AlertStatusFilter>('all');
    const [alertSort, setAlertSort] = useState<AlertSortKey>('newest');
    const [alertPage, setAlertPage] = useState(1);
    const [alertPageSize, setAlertPageSize] = useState(10);

    // Trạng thái tìm kiếm, lọc, sắp xếp và phân trang cho tab Tồn kho theo đầu sách
    const [stockQuery, setStockQuery] = useState('');
    const [stockFilter, setStockFilter] = useState<StockStatusFilter>('all');
    const [stockSort, setStockSort] = useState<StockSortKey>('stock_asc');
    const [stockPage, setStockPage] = useState(1);
    const [stockPageSize, setStockPageSize] = useState(10);

    // Trạng thái tìm kiếm, sắp xếp và phân trang cho tab Lịch sử biến động
    const [movementQuery, setMovementQuery] = useState('');
    const [movementSort, setMovementSort] = useState<MovementSortKey>('newest');
    const [movementPage, setMovementPage] = useState(1);
    const [movementPageSize, setMovementPageSize] = useState(10);

    const filteredAlerts = useMemo(() => {
        const keyword = normalizeText(alertQuery.trim());
        const list = alerts.filter((a) => {
            if (alertFilter !== 'all' && a.status !== alertFilter) return false;
            if (!keyword) return true;
            const target = normalizeText(`ALT-${a.id} ${a.bookTitle} ${a.isbn}`);
            return target.includes(keyword);
        });

        return [...list].sort((a, b) => {
            if (alertSort === 'stock_asc') {
                return a.currentStock - b.currentStock || b.id - a.id;
            }
            if (alertSort === 'title_asc') {
                return a.bookTitle.localeCompare(b.bookTitle, 'vi');
            }
            return new Date(b.createdAt).getTime() - new Date(a.createdAt).getTime() || b.id - a.id;
        });
    }, [alerts, alertQuery, alertFilter, alertSort]);

    const filteredBooks = useMemo(() => {
        const keyword = normalizeText(stockQuery.trim());
        const list = books.filter((b) => {
            const level = lowStockThreshold ?? b.reorderLevel ?? 5;
            if (stockFilter === 'out' && b.stockCount > 0) return false;
            if (stockFilter === 'low' && (b.stockCount <= 0 || b.stockCount > level)) return false;
            if (stockFilter === 'ok' && b.stockCount <= level) return false;
            if (!keyword) return true;
            const target = normalizeText(`#${b.id} ${b.title} ${b.isbn}`);
            return target.includes(keyword);
        });

        return [...list].sort((a, b) => {
            if (stockSort === 'stock_desc') return b.stockCount - a.stockCount || a.id - b.id;
            if (stockSort === 'id_asc') return a.id - b.id;
            if (stockSort === 'title_asc') return a.title.localeCompare(b.title, 'vi');
            return a.stockCount - b.stockCount || a.id - b.id;
        });
    }, [books, lowStockThreshold, stockQuery, stockFilter, stockSort]);

    const filteredMovements = useMemo(() => {
        const keyword = normalizeText(movementQuery.trim());
        const list = movements.filter((m) => {
            if (!keyword) return true;
            const target = normalizeText(`${m.bookTitle} ${m.isbn} ${m.reason} ${m.movementType}`);
            return target.includes(keyword);
        });

        return [...list].sort((a, b) => {
            if (movementSort === 'oldest') {
                return new Date(a.createdAt).getTime() - new Date(b.createdAt).getTime() || a.id - b.id;
            }
            if (movementSort === 'change_desc') {
                return Math.abs(b.quantityChange) - Math.abs(a.quantityChange) || b.id - a.id;
            }
            return new Date(b.createdAt).getTime() - new Date(a.createdAt).getTime() || b.id - a.id;
        });
    }, [movements, movementQuery, movementSort]);

    const safeAlertPage = Math.min(alertPage, Math.max(1, Math.ceil(filteredAlerts.length / alertPageSize)));
    const pagedAlerts = filteredAlerts.slice(
        (safeAlertPage - 1) * alertPageSize,
        safeAlertPage * alertPageSize
    );

    const safeStockPage = Math.min(stockPage, Math.max(1, Math.ceil(filteredBooks.length / stockPageSize)));
    const pagedBooks = filteredBooks.slice(
        (safeStockPage - 1) * stockPageSize,
        safeStockPage * stockPageSize
    );

    const safeMovementPage = Math.min(
        movementPage,
        Math.max(1, Math.ceil(filteredMovements.length / movementPageSize))
    );
    const pagedMovements = filteredMovements.slice(
        (safeMovementPage - 1) * movementPageSize,
        safeMovementPage * movementPageSize
    );

    return (
        <div>
            <div className={styles.subTabBar} role="tablist" aria-label="Phân mục cảnh báo và biến động kho">
                <button
                    type="button"
                    role="tab"
                    aria-selected={subTab === 'alerts'}
                    className={`${styles.subTabBtn} ${subTab === 'alerts' ? styles.subTabActive : ''}`}
                    onClick={() => setSubTab('alerts')}
                >
                    <AlertTriangle size={15} />
                    Cảnh báo chưa xử lý
                    <span className={styles.subTabCount}>{alerts.length}</span>
                </button>
                <button
                    type="button"
                    role="tab"
                    aria-selected={subTab === 'stock'}
                    className={`${styles.subTabBtn} ${subTab === 'stock' ? styles.subTabActive : ''}`}
                    onClick={() => setSubTab('stock')}
                >
                    <SlidersHorizontal size={15} />
                    Tồn kho theo đầu sách
                    <span className={styles.subTabCount}>{books.length}</span>
                </button>
                <button
                    type="button"
                    role="tab"
                    aria-selected={subTab === 'movements'}
                    className={`${styles.subTabBtn} ${subTab === 'movements' ? styles.subTabActive : ''}`}
                    onClick={() => setSubTab('movements')}
                >
                    <History size={15} />
                    Lịch sử biến động
                    <span className={styles.subTabCount}>{movements.length}</span>
                </button>
            </div>

            {subTab === 'alerts' && (
                <div className={styles.subTabPanel} role="tabpanel">
                    <div className={styles.subFilterBar}>
                        <div className={styles.subFilterControls}>
                            <div className={styles.searchWrap}>
                                <Search size={16} />
                                <input
                                    className={styles.searchInput}
                                    placeholder="Tìm mã ALT, tên sách, ISBN..."
                                    value={alertQuery}
                                    onChange={(e) => {
                                        setAlertQuery(e.target.value);
                                        setAlertPage(1);
                                    }}
                                />
                            </div>
                            <div className={styles.filterChips}>
                                {(
                                    [
                                        ['all', 'Tất cả'],
                                        ['OutOfStock', 'Hết hàng'],
                                        ['LowStock', 'Sắp hết hàng'],
                                    ] as const
                                ).map(([value, label]) => (
                                    <button
                                        key={value}
                                        type="button"
                                        className={`${styles.filterChip} ${
                                            alertFilter === value ? styles.filterChipActive : ''
                                        }`}
                                        onClick={() => {
                                            setAlertFilter(value);
                                            setAlertPage(1);
                                        }}
                                    >
                                        {label}
                                    </button>
                                ))}
                            </div>
                        </div>
                        <select
                            className={styles.filterSelect}
                            aria-label="Sắp xếp cảnh báo"
                            value={alertSort}
                            onChange={(e) => {
                                setAlertSort(e.target.value as AlertSortKey);
                                setAlertPage(1);
                            }}
                        >
                            <option value="newest">Mới phát hiện nhất</option>
                            <option value="stock_asc">Tồn kho thấp nhất</option>
                            <option value="title_asc">Tên sách A → Z</option>
                        </select>
                    </div>

                    <div className={styles.tableScrollWrap}>
                        <table className={styles.dataTable}>
                            <thead>
                                <tr>
                                    <th>Mã cảnh báo</th>
                                    <th>Đầu sách & ISBN</th>
                                    <th>Tồn kho hiện tại</th>
                                    <th>Ngưỡng tối thiểu</th>
                                    <th>Mức độ cảnh báo</th>
                                    <th>Thời gian phát hiện</th>
                                    <th>Hành động xử lý</th>
                                </tr>
                            </thead>
                            <tbody>
                                {pagedAlerts.length === 0 ? (
                                    <tr>
                                        <td colSpan={7} className={styles.emptyState}>
                                            {alerts.length === 0
                                                ? 'Hiện không có cảnh báo tồn kho nào chưa xử lý.'
                                                : 'Không có cảnh báo phù hợp với điều kiện lọc.'}
                                        </td>
                                    </tr>
                                ) : (
                                    pagedAlerts.map((a) => (
                                        <tr key={a.id}>
                                            <td>
                                                <span className={styles.codeChip}>ALT-{a.id}</span>
                                            </td>
                                            <td>
                                                <div className={styles.cellTitle}>
                                                    <strong>{a.bookTitle || `Sách #${a.bookId}`}</strong>
                                                    <span>ISBN: {a.isbn}</span>
                                                </div>
                                            </td>
                                            <td style={{ fontWeight: 800, color: '#dc2626', fontSize: 15 }}>
                                                {a.currentStock} cuốn
                                            </td>
                                            <td style={{ fontWeight: 700 }}>{a.minThreshold} cuốn</td>
                                            <td>
                                                <span
                                                    className={`${styles.statusBadge} ${
                                                        a.status === 'OutOfStock'
                                                            ? styles.badgeDanger
                                                            : styles.badgeWarning
                                                    }`}
                                                >
                                                    {a.status === 'OutOfStock'
                                                        ? 'Hết hàng (OutOfStock)'
                                                        : 'Sắp hết hàng (LowStock)'}
                                                </span>
                                            </td>
                                            <td>{new Date(a.createdAt).toLocaleString('vi-VN')}</td>
                                            <td>
                                                <div className={styles.actionBtns}>
                                                    <button
                                                        type="button"
                                                        className={styles.btnTable}
                                                        onClick={() => openCreatePoModal(a.bookId)}
                                                    >
                                                        <Plus size={13} /> Lập phiếu nhập bổ sung
                                                    </button>
                                                    <button
                                                        type="button"
                                                        className={`${styles.btnTable} ${styles.success}`}
                                                        onClick={() => void handleResolveAlert(a.id)}
                                                    >
                                                        <CheckCircle2 size={13} /> Đánh dấu đã xử lý
                                                    </button>
                                                </div>
                                            </td>
                                        </tr>
                                    ))
                                )}
                            </tbody>
                        </table>
                    </div>

                    <BookPagination
                        variant="admin"
                        page={safeAlertPage}
                        pageSize={alertPageSize}
                        totalCount={filteredAlerts.length}
                        pageSizes={[5, 10, 20]}
                        itemLabel="cảnh báo"
                        onPageChange={setAlertPage}
                        onPageSizeChange={(size) => {
                            setAlertPageSize(size);
                            setAlertPage(1);
                        }}
                    />
                </div>
            )}

            {subTab === 'stock' && (
                <div className={styles.subTabPanel} role="tabpanel">
                    <div className={styles.subFilterBar}>
                        <div className={styles.subFilterControls}>
                            <div className={styles.searchWrap}>
                                <Search size={16} />
                                <input
                                    className={styles.searchInput}
                                    placeholder="Tìm mã sách, tên sách, ISBN..."
                                    value={stockQuery}
                                    onChange={(e) => {
                                        setStockQuery(e.target.value);
                                        setStockPage(1);
                                    }}
                                />
                            </div>
                            <div className={styles.filterChips}>
                                {(
                                    [
                                        ['all', 'Tất cả'],
                                        ['out', 'Hết hàng'],
                                        ['low', 'Chạm ngưỡng'],
                                        ['ok', 'An toàn'],
                                    ] as const
                                ).map(([value, label]) => (
                                    <button
                                        key={value}
                                        type="button"
                                        className={`${styles.filterChip} ${
                                            stockFilter === value ? styles.filterChipActive : ''
                                        }`}
                                        onClick={() => {
                                            setStockFilter(value);
                                            setStockPage(1);
                                        }}
                                    >
                                        {label}
                                    </button>
                                ))}
                            </div>
                        </div>
                        <select
                            className={styles.filterSelect}
                            aria-label="Sắp xếp tồn kho"
                            value={stockSort}
                            onChange={(e) => {
                                setStockSort(e.target.value as StockSortKey);
                                setStockPage(1);
                            }}
                        >
                            <option value="stock_asc">Tồn kho tăng dần</option>
                            <option value="stock_desc">Tồn kho giảm dần</option>
                            <option value="id_asc">Mã sách tăng dần</option>
                            <option value="title_asc">Tên sách A → Z</option>
                        </select>
                    </div>

                    <div className={styles.tableScrollWrap}>
                        <table className={styles.dataTable}>
                            <thead>
                                <tr>
                                    <th>Mã sách</th>
                                    <th>Tên đầu sách & ISBN</th>
                                    <th>Tồn kho thực tế</th>
                                    <th>Ngưỡng tối thiểu</th>
                                    <th>Tình trạng tồn kho</th>
                                </tr>
                            </thead>
                            <tbody>
                                {pagedBooks.length === 0 ? (
                                    <tr>
                                        <td colSpan={5} className={styles.emptyState}>
                                            Không có đầu sách nào phù hợp với điều kiện lọc.
                                        </td>
                                    </tr>
                                ) : (
                                    pagedBooks.map((b) => {
                                        const level = lowStockThreshold ?? b.reorderLevel ?? 5;
                                        const isLow = b.stockCount <= level;
                                        return (
                                            <tr key={b.id}>
                                                <td>
                                                    <span className={styles.codeChip}>#{b.id}</span>
                                                </td>
                                                <td>
                                                    <div className={styles.cellTitle}>
                                                        <strong>{b.title}</strong>
                                                        <span>ISBN: {b.isbn}</span>
                                                    </div>
                                                </td>
                                                <td
                                                    style={{
                                                        fontWeight: 800,
                                                        color: isLow ? '#dc2626' : '#0d226b',
                                                    }}
                                                >
                                                    {b.stockCount} cuốn
                                                </td>
                                                <td style={{ fontWeight: 700 }}>{level} cuốn</td>
                                                <td>
                                                    <span
                                                        className={`${styles.statusBadge} ${
                                                            b.stockCount <= 0
                                                                ? styles.badgeDanger
                                                                : isLow
                                                                  ? styles.badgeWarning
                                                                  : styles.badgeSuccess
                                                        }`}
                                                    >
                                                        {b.stockCount <= 0
                                                            ? 'Hết hàng'
                                                            : isLow
                                                              ? 'Chạm ngưỡng cảnh báo'
                                                              : 'An toàn'}
                                                    </span>
                                                </td>
                                            </tr>
                                        );
                                    })
                                )}
                            </tbody>
                        </table>
                    </div>

                    <BookPagination
                        variant="admin"
                        page={safeStockPage}
                        pageSize={stockPageSize}
                        totalCount={filteredBooks.length}
                        pageSizes={[5, 10, 20]}
                        itemLabel="đầu sách"
                        onPageChange={setStockPage}
                        onPageSizeChange={(size) => {
                            setStockPageSize(size);
                            setStockPage(1);
                        }}
                    />
                </div>
            )}

            {subTab === 'movements' && (
                <div className={styles.subTabPanel} role="tabpanel">
                    <div className={styles.subFilterBar}>
                        <div className={styles.subFilterControls}>
                            <div className={styles.searchWrap}>
                                <Search size={16} />
                                <input
                                    className={styles.searchInput}
                                    placeholder="Tìm tên sách, ISBN, chứng từ..."
                                    value={movementQuery}
                                    onChange={(e) => {
                                        setMovementQuery(e.target.value);
                                        setMovementPage(1);
                                    }}
                                />
                            </div>
                            <select
                                className={styles.filterSelect}
                                aria-label="Lọc loại giao dịch kho"
                                value={movementTypeFilter}
                                onChange={(e) => {
                                    setMovementPage(1);
                                    void handleFilterMovements(e.target.value);
                                }}
                            >
                                <option value="">Tất cả biến động kho</option>
                                <option value="Import">Nhập kho (Import)</option>
                                <option value="Sale">Xuất bán (Sale)</option>
                                <option value="Audit_Adjustment">Cân bằng kiểm kê</option>
                            </select>
                        </div>
                        <select
                            className={styles.filterSelect}
                            aria-label="Sắp xếp biến động kho"
                            value={movementSort}
                            onChange={(e) => {
                                setMovementSort(e.target.value as MovementSortKey);
                                setMovementPage(1);
                            }}
                        >
                            <option value="newest">Mới nhất trước</option>
                            <option value="oldest">Cũ nhất trước</option>
                            <option value="change_desc">Biến động lớn nhất</option>
                        </select>
                    </div>

                    <div className={styles.tableScrollWrap}>
                        <table className={styles.dataTable}>
                            <thead>
                                <tr>
                                    <th>Thời gian ghi nhận</th>
                                    <th>Đầu sách</th>
                                    <th>Loại giao dịch</th>
                                    <th>Tồn trước</th>
                                    <th>Số lượng thay đổi</th>
                                    <th>Tồn sau</th>
                                    <th>Chứng từ / Lý do</th>
                                </tr>
                            </thead>
                            <tbody>
                                {pagedMovements.length === 0 ? (
                                    <tr>
                                        <td colSpan={7} className={styles.emptyState}>
                                            {movements.length === 0
                                                ? 'Chưa có lịch sử biến động kho. Khi bạn duyệt Phiếu nhập kho, lịch sử sẽ tự động ghi vết tại đây!'
                                                : 'Không có giao dịch nào phù hợp với điều kiện lọc.'}
                                        </td>
                                    </tr>
                                ) : (
                                    pagedMovements.map((m) => (
                                        <tr key={m.id}>
                                            <td>{new Date(m.createdAt).toLocaleString('vi-VN')}</td>
                                            <td>
                                                <div className={styles.cellTitle}>
                                                    <strong>{m.bookTitle || `Sách #${m.bookId}`}</strong>
                                                    <span>ISBN: {m.isbn}</span>
                                                </div>
                                            </td>
                                            <td>
                                                <span className={`${styles.statusBadge} ${styles.badgeInfo}`}>
                                                    {m.movementType}
                                                </span>
                                            </td>
                                            <td style={{ fontWeight: 600 }}>{m.stockBefore}</td>
                                            <td
                                                style={{
                                                    fontWeight: 800,
                                                    color: m.quantityChange >= 0 ? '#15803d' : '#dc2626',
                                                }}
                                            >
                                                {m.quantityChange >= 0 ? `+${m.quantityChange}` : m.quantityChange}
                                            </td>
                                            <td style={{ fontWeight: 800, color: '#0d226b' }}>{m.stockAfter}</td>
                                            <td>{m.reason}</td>
                                        </tr>
                                    ))
                                )}
                            </tbody>
                        </table>
                    </div>

                    <BookPagination
                        variant="admin"
                        page={safeMovementPage}
                        pageSize={movementPageSize}
                        totalCount={filteredMovements.length}
                        pageSizes={[5, 10, 20]}
                        itemLabel="giao dịch"
                        onPageChange={setMovementPage}
                        onPageSizeChange={(size) => {
                            setMovementPageSize(size);
                            setMovementPage(1);
                        }}
                    />
                </div>
            )}
        </div>
    );
};
