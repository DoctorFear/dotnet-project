import React, { useMemo, useState } from 'react';
import {
    Search,
    RefreshCw,
    CheckCircle2,
    XCircle,
    Eye,
    X,
} from 'lucide-react';
import BookPagination from '../../common/BookPagination';
import { useStaffShipperManagement } from '../../../hooks/useStaffShipperManagement';
import styles from '../../../pages/WarehouseLogisticsPage.module.css';

export const StaffShipperManagement: React.FC = () => {
    const {
        toast,
        shippers,
        shipperAreaFilter,
        setShipperAreaFilter,
        shipperStatusFilter,
        setShipperStatusFilter,
        selectedShipperOrders,
        setSelectedShipperOrders,
        loadShippers,
        handleViewShipperOrders,
        handleUnassignOrder,
    } = useStaffShipperManagement();

    const [page, setPage] = useState(1);
    const [pageSize, setPageSize] = useState(10);

    const safePage = Math.min(page, Math.max(1, Math.ceil(shippers.length / pageSize)));
    const pagedShippers = useMemo(() => {
        const start = (safePage - 1) * pageSize;
        return shippers.slice(start, start + pageSize);
    }, [shippers, safePage, pageSize]);

    return (
        <>
            {toast && (
                <div
                    className={`${styles.toastBanner} ${
                        toast.type === 'success' ? styles.toastSuccess : styles.toastError
                    }`}
                >
                    {toast.type === 'success' ? <CheckCircle2 size={18} /> : <XCircle size={18} />}
                    <span>{toast.text}</span>
                </div>
            )}

            <div className={styles.pageStack}>
                {/* Bảng danh sách Shipper */}
                <section className={styles.panel}>
                    <div className={styles.panelHeader}>
                        <div className={styles.toolbar}>
                            <div className={styles.toolbarLeft}>
                                <div className={styles.searchWrap}>
                                    <Search size={16} />
                                    <input
                                        className={styles.searchInput}
                                        placeholder="Tìm theo khu vực phụ trách (Quận 1, Thủ Đức...)"
                                        value={shipperAreaFilter}
                                        onChange={(e) => setShipperAreaFilter(e.target.value)}
                                    />
                                </div>
                                <select
                                    className={styles.filterSelect}
                                    value={shipperStatusFilter}
                                    onChange={(e) => setShipperStatusFilter(e.target.value)}
                                >
                                    <option value="">Mọi trạng thái hoạt động</option>
                                    <option value="Active">Đang sẵn sàng (Active)</option>
                                    <option value="Busy">Đang bận giao (Busy)</option>
                                    <option value="Off">Nghỉ ca (Off)</option>
                                </select>
                                <button
                                    type="button"
                                    className={styles.btnSecondary}
                                    onClick={() => {
                                        setPage(1);
                                        void loadShippers();
                                    }}
                                >
                                    <RefreshCw size={14} /> Lọc danh sách
                                </button>
                            </div>
                        </div>
                    </div>

                    <table className={styles.dataTable}>
                        <thead>
                            <tr>
                                <th>Mã Shipper</th>
                                <th>Họ và tên Shipper</th>
                                <th>Số điện thoại</th>
                                <th>Khu vực hoạt động</th>
                                <th>Tải đơn hiện tại</th>
                                <th>Thao tác</th>
                            </tr>
                        </thead>
                        <tbody>
                            {pagedShippers.map((s) => {
                                const ratio = Math.min(
                                    100,
                                    Math.round((s.activeOrdersCount / Math.max(1, s.maxConcurrentOrders)) * 100)
                                );
                                const isFull = s.activeOrdersCount >= s.maxConcurrentOrders;
                                return (
                                    <tr key={s.id}>
                                        <td>
                                            <span className={styles.codeChip}>SHP-{s.id}</span>
                                        </td>
                                        <td style={{ fontWeight: 700 }}>{s.name}</td>
                                        <td>{s.phone}</td>
                                        <td>{s.area}</td>
                                        <td>
                                            <div className={styles.workloadWrap}>
                                                <div className={styles.workloadText}>
                                                    <span>
                                                        {s.activeOrdersCount} / {s.maxConcurrentOrders} đơn
                                                    </span>
                                                    <span style={{ color: isFull ? '#dc2626' : '#15803d' }}>
                                                        {isFull ? 'Đầy tải' : 'Còn nhận đơn'}
                                                    </span>
                                                </div>
                                                <div className={styles.workloadBar}>
                                                    <div
                                                        className={`${styles.workloadFill} ${
                                                            isFull ? styles.full : ''
                                                        }`}
                                                        style={{ width: `${ratio}%` }}
                                                    />
                                                </div>
                                            </div>
                                        </td>
                                        <td>
                                            <div className={styles.actionBtns}>
                                                <button
                                                    type="button"
                                                    className={styles.btnTable}
                                                    onClick={() => void handleViewShipperOrders(s)}
                                                >
                                                    <Eye size={13} /> Xem đơn ({s.activeOrdersCount})
                                                </button>
                                            </div>
                                        </td>
                                    </tr>
                                );
                            })}
                        </tbody>
                    </table>

                    <BookPagination
                        variant="admin"
                        page={safePage}
                        pageSize={pageSize}
                        totalCount={shippers.length}
                        itemLabel="shipper"
                        onPageChange={setPage}
                        onPageSizeChange={(nextSize) => {
                            setPageSize(nextSize);
                            setPage(1);
                        }}
                    />
                </section>
            </div>

            {/* Modal Xem Danh sách Vận đơn của Shipper */}
            {selectedShipperOrders && (
                <div className={styles.overlay}>
                    <div className={styles.modal}>
                        <div className={styles.modalHeader}>
                            <div>
                                <h3>
                                    Danh sách Vận đơn của Shipper: {selectedShipperOrders.shipper.name} (
                                    {selectedShipperOrders.orders.length} đơn)
                                </h3>
                                <p>
                                    SĐT: {selectedShipperOrders.shipper.phone} • Khu vực:{' '}
                                    {selectedShipperOrders.shipper.area} • Tải hiện tại:{' '}
                                    {selectedShipperOrders.shipper.activeOrdersCount}/
                                    {selectedShipperOrders.shipper.maxConcurrentOrders} đơn
                                </p>
                            </div>
                            <button
                                type="button"
                                className={styles.modalClose}
                                onClick={() => setSelectedShipperOrders(null)}
                            >
                                <X size={18} />
                            </button>
                        </div>
                        <div className={styles.modalBody}>
                            <table className={styles.dataTable}>
                                <thead>
                                    <tr>
                                        <th>Mã vận đơn</th>
                                        <th>Khách hàng</th>
                                        <th>Địa chỉ giao / thu hồi</th>
                                        <th>Tổng tiền</th>
                                        <th>Trạng thái đơn</th>
                                        <th>Thao tác</th>
                                    </tr>
                                </thead>
                                <tbody>
                                    {selectedShipperOrders.orders.length === 0 ? (
                                        <tr>
                                            <td colSpan={6} className={styles.emptyState}>
                                                Shipper này hiện chưa có vận đơn nào được phân công.
                                            </td>
                                        </tr>
                                    ) : (
                                        selectedShipperOrders.orders.map((o) => (
                                            <tr key={o.orderId}>
                                                <td>
                                                    <span className={styles.codeChip}>{o.orderCode}</span>
                                                </td>
                                                <td style={{ fontWeight: 700 }}>{o.customerName}</td>
                                                <td>{o.shippingAddress || 'Chưa cập nhật địa chỉ'}</td>
                                                <td style={{ fontWeight: 700 }}>
                                                    {o.finalAmount.toLocaleString('vi-VN')} đ
                                                </td>
                                                <td>
                                                    <span
                                                        className={`${styles.statusBadge} ${styles.badgeInfo}`}
                                                    >
                                                        {o.status}
                                                    </span>
                                                </td>
                                                <td>
                                                    <button
                                                        type="button"
                                                        className={`${styles.btnTable} ${styles.danger}`}
                                                        onClick={() => void handleUnassignOrder(o.orderId)}
                                                    >
                                                        <XCircle size={13} /> Thu hồi / Hủy gán
                                                    </button>
                                                </td>
                                            </tr>
                                        ))
                                    )}
                                </tbody>
                            </table>
                        </div>
                        <div className={styles.modalFooter}>
                            <button
                                type="button"
                                className={styles.btnSecondary}
                                onClick={() => setSelectedShipperOrders(null)}
                            >
                                Đóng
                            </button>
                        </div>
                    </div>
                </div>
            )}
        </>
    );
};

export default StaffShipperManagement;
