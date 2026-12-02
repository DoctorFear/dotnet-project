import { requestApi, requestBlob } from './apiClient';
import type { Order, OrderHistoryFilters, PagedResult } from '../types/order';

export const getMyOrders = async (pageNumber = 1, pageSize = 50, filters: OrderHistoryFilters = {}): Promise<PagedResult<Order>> => {
    const query = new URLSearchParams({ pageNumber: String(pageNumber), pageSize: String(pageSize) });
    Object.entries(filters).forEach(([key, value]) => { if (value && value !== 'all') query.set(key, value); });
    return requestApi<PagedResult<Order>>(`/order?${query}`);
};

export const getOrderDetail = async (orderId: number | string): Promise<Order> => {
    return requestApi<Order>(`/order/${orderId}`);
};

// Tải file hóa đơn PDF của đơn hàng từ máy chủ
export const getOrderInvoicePdf = async (orderId: number | string): Promise<Blob> => {
    const pdf = await requestBlob(`/order/${orderId}/invoice-pdf`, {
        headers: { Accept: 'application/pdf' },
    });
    if (pdf.type !== 'application/pdf' || pdf.size === 0) {
        throw new Error('Hệ thống chưa trả về file hóa đơn PDF hợp lệ.');
    }
    return pdf;
};

export const cancelOrder = async (orderId: number, bankAccount?: string): Promise<{ message: string }> => {
    return requestApi<{ message: string }>(`/order/${orderId}/cancel`, {
        method: 'POST',
        body: JSON.stringify({ bankAccount: bankAccount?.trim() || null }),
    });
};

export const requestRefundOrder = async (orderId: number): Promise<{ message: string }> => {
    return requestApi<{ message: string }>(`/order/${orderId}/request-refund`, { method: 'POST' });
};

