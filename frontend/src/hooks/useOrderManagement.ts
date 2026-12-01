import { useState, useEffect, useCallback } from 'react';
import { getPagedOrdersAdmin, updateOrderStatus, approveOrderPoints, revokeOrderPoints } from '../services/orderServiceAdmin';
import { getOrderDetail } from '../services/orderService';
import type { Order } from '../types/order';
import { OrderStatus } from '../types/order';
import type { ToastMessage } from '../components/common/ToastNotification';

export const useOrderManagement = () => {
    const [orders, setOrders] = useState<Order[]>([]);
    const [totalCount, setTotalCount] = useState(0);
    const [isLoading, setIsLoading] = useState(true);
    const [isUpdatingStatus, setIsUpdatingStatus] = useState(false);
    const [error, setError] = useState('');

    const [isManagingPoints, setIsManagingPoints] = useState(false);

    const [page, setPage] = useState(1);
    const [pageSize, setPageSize] = useState(10);
    const [statusFilter, setStatusFilter] = useState<OrderStatus | ''>('');
    const [searchKeyword, setSearchKeyword] = useState('');

    const [selectedOrder, setSelectedOrder] = useState<Order | null>(null);
    const [isDetailModalOpen, setIsDetailModalOpen] = useState(false);
    const [toasts, setToasts] = useState<ToastMessage[]>([]);

    const addToast = (message: string, type: 'success' | 'error' | 'info' = 'success') => {
        setToasts((prev) => [...prev, { id: Date.now().toString(), message, type }]);
    };

    const removeToast = (id: string) => setToasts((prev) => prev.filter((t) => t.id !== id));

    const loadOrders = useCallback(async () => {
        setIsLoading(true);
        try {
            const result = await getPagedOrdersAdmin(
                page,
                pageSize,
                statusFilter ? Number(statusFilter) : undefined,
                searchKeyword
            );
            setOrders(result.items);
            setTotalCount(result.totalCount);
            setError('');
        } catch (err) {
            setError(err instanceof Error ? err.message : 'Không thể tải dữ liệu đơn hàng.');
        } finally {
            setIsLoading(false);
        }
    }, [page, pageSize, statusFilter, searchKeyword]);

    useEffect(() => {
        loadOrders();
    }, [loadOrders]);

    const openOrderDetail = async (id: number) => {
        try {
            const detail = await getOrderDetail(id);
            setSelectedOrder(detail);
            setIsDetailModalOpen(true);
        } catch {
            addToast('Không thể tải chi tiết đơn hàng.', 'error');
        }
    };

    const closeDetailModal = () => {
        if (isUpdatingStatus) return;
        setIsDetailModalOpen(false);
        setSelectedOrder(null);
    };

    const changeOrderStatus = async (id: number, newStatus: OrderStatus): Promise<boolean> => {
        setIsUpdatingStatus(true);
        try {
            await updateOrderStatus(id, newStatus);
            addToast('Cập nhật trạng thái thành công.', 'success');
            await loadOrders();
            if (selectedOrder && selectedOrder.id === id) {
                const refreshed = await getOrderDetail(id).catch(() => null);
                setSelectedOrder(refreshed ?? { ...selectedOrder, status: newStatus });
            }
            return true;
        } catch (err) {
            addToast(err instanceof Error ? err.message : 'Lỗi cập nhật trạng thái.', 'error');
            return false;
        } finally {
            setIsUpdatingStatus(false);
        }
    };

    const handleApprovePoints = async (orderId: number): Promise<boolean> => {
        setIsManagingPoints(true);
        try {
            const res = await approveOrderPoints(orderId);
            addToast(res.message, 'success');
            await loadOrders();
            if (selectedOrder && selectedOrder.id === orderId) {
                const refreshed = await getOrderDetail(orderId);
                setSelectedOrder(refreshed);
            }
            return true;
        } catch (err) {
            addToast(err instanceof Error ? err.message : 'Lỗi duyệt cộng điểm.', 'error');
            return false;
        } finally {
            setIsManagingPoints(false);
        }
    };

    const handleRevokePoints = async (orderId: number, reason?: string): Promise<boolean> => {
        setIsManagingPoints(true);
        try {
            const res = await revokeOrderPoints(orderId, reason);
            addToast(res.message, 'success');
            await loadOrders();
            if (selectedOrder && selectedOrder.id === orderId) {
                const refreshed = await getOrderDetail(orderId);
                setSelectedOrder(refreshed);
            }
            return true;
        } catch (err) {
            addToast(err instanceof Error ? err.message : 'Lỗi thu hồi điểm.', 'error');
            return false;
        } finally {
            setIsManagingPoints(false);
        }
    };

    return {
        orders,
        totalCount,
        isLoading,
        isUpdatingStatus,
        error,
        page,
        pageSize,
        statusFilter,
        searchKeyword,
        selectedOrder,
        isDetailModalOpen,
        toasts,
        setPage,
        setPageSize,
        setStatusFilter,
        setSearchKeyword,
        openOrderDetail,
        closeDetailModal,
        changeOrderStatus,
        removeToast,
        loadOrders,
        isManagingPoints,
        handleApprovePoints,
        handleRevokePoints
    };
};