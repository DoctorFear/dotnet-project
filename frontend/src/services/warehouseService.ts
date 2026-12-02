import { requestApi } from './apiClient';
import type {
    SupplierDto,
    CreateSupplierPayload,
    PurchaseOrderDto,
    CreatePurchaseOrderPayload,
    UpdatePurchaseOrderPayload,
    StockAlertDto,
    StockMovementDto,
    SimpleBookOption,
} from '../types/warehouse';

export const warehouseService = {
    // 1. SUPPLIERS
    getSuppliers: (searchKeyword = '', status = '') => {
        const params = new URLSearchParams();
        if (searchKeyword) params.set('searchKeyword', searchKeyword);
        if (status) params.set('status', status);
        const query = params.toString();
        return requestApi<SupplierDto[]>(`/Suppliers${query ? `?${query}` : ''}`);
    },

    createSupplier: (payload: CreateSupplierPayload) =>
        requestApi<SupplierDto>('/Suppliers', {
            method: 'POST',
            body: JSON.stringify(payload),
        }),

    updateSupplier: (id: number, payload: CreateSupplierPayload) =>
        requestApi<{ message: string }>(`/Suppliers/${id}`, {
            method: 'PUT',
            body: JSON.stringify(payload),
        }),

    updateSupplierStatus: (id: number, status: string) =>
        requestApi<{ message: string }>(`/Suppliers/${id}/status`, {
            method: 'PATCH',
            body: JSON.stringify({ status }),
        }),

    // 2. PURCHASE ORDERS
    getPurchaseOrders: (status = '', supplierId?: number, searchKeyword = '') => {
        const params = new URLSearchParams();
        if (status) params.set('status', status);
        if (supplierId) params.set('supplierId', String(supplierId));
        if (searchKeyword) params.set('searchKeyword', searchKeyword);
        const query = params.toString();
        return requestApi<PurchaseOrderDto[]>(`/PurchaseOrders${query ? `?${query}` : ''}`);
    },

    createPurchaseOrder: (payload: CreatePurchaseOrderPayload) =>
        requestApi<PurchaseOrderDto>('/PurchaseOrders', {
            method: 'POST',
            body: JSON.stringify(payload),
        }),

    updatePurchaseOrder: (id: number, payload: UpdatePurchaseOrderPayload) =>
        requestApi<{ message: string }>(`/PurchaseOrders/${id}`, {
            method: 'PUT',
            body: JSON.stringify(payload),
        }),

    approvePurchaseOrder: (
        id: number,
        payload?: { notes?: string; receivedItems?: { bookId: number; receivedQuantity: number }[] }
    ) =>
        requestApi<{ message: string; data: PurchaseOrderDto }>(`/PurchaseOrders/${id}/approve`, {
            method: 'POST',
            body: JSON.stringify(payload ?? { receivedItems: [] }),
        }),

    cancelPurchaseOrder: (id: number, cancelReason: string) =>
        requestApi<{ message: string }>(`/PurchaseOrders/${id}/cancel`, {
            method: 'POST',
            body: JSON.stringify({ cancelReason }),
        }),

    // 3. INVENTORY ALERTS & MOVEMENTS
    getActiveAlerts: () => requestApi<StockAlertDto[]>('/Inventory/alerts/active'),

    scanStockAlerts: () => requestApi<StockAlertDto[]>('/Inventory/alerts/scan', { method: 'POST' }),

    resolveAlert: (id: number) =>
        requestApi<{ message: string }>(`/Inventory/alerts/${id}/resolve`, { method: 'PUT' }),

    updateThreshold: (bookId: number, newThreshold: number) =>
        requestApi<{ message: string }>('/Inventory/threshold', {
            method: 'PUT',
            body: JSON.stringify({ bookId, newThreshold }),
        }),

    getStockMovements: (bookId?: number, movementType = '') => {
        const params = new URLSearchParams();
        if (bookId) params.set('bookId', String(bookId));
        if (movementType) params.set('movementType', movementType);
        const query = params.toString();
        return requestApi<StockMovementDto[]>(`/Inventory/movements${query ? `?${query}` : ''}`);
    },

    getBooksForSelect: async (): Promise<SimpleBookOption[]> => {
        try {
            const stocks = await requestApi<Record<string, unknown>[]>('/Inventory/stocks');
            if (Array.isArray(stocks) && stocks.length > 0) {
                return stocks.map((s) => ({
                    id: Number(s.bookId ?? s.BookId ?? 0),
                    title: String(s.bookTitle ?? s.BookTitle ?? ''),
                    isbn: String(s.isbn ?? s.Isbn ?? ''),
                    physicalPrice: Number(s.physicalPrice ?? s.PhysicalPrice ?? 85000),
                    stockCount: Number(s.quantityOnHand ?? s.QuantityOnHand ?? 0),
                    reorderLevel: Number(s.reorderLevel ?? s.ReorderLevel ?? 5),
                }));
            }
        } catch {
            // fallback below
        }

        try {
            const [json, alertsJson] = await Promise.all([
                requestApi<Record<string, unknown>>('/Book?PageIndex=1&PageSize=100'),
                requestApi<Record<string, unknown>[]>('/Inventory/alerts/active').catch(() => []),
            ]);
            const thresholdMap = new Map<number, number>();
            if (Array.isArray(alertsJson)) {
                alertsJson.forEach((a) => {
                    const bid = Number(a.bookId ?? a.BookId ?? 0);
                    const minT = Number(a.minThreshold ?? a.MinThreshold ?? 5);
                    if (bid > 0) thresholdMap.set(bid, minT);
                });
            }

            const dataObj = json?.data as Record<string, unknown> | undefined;
            const rawItems = dataObj?.items ?? json?.items ?? (Array.isArray(json) ? json : []);
            const items = Array.isArray(rawItems) ? (rawItems as Record<string, unknown>[]) : [];
            return items.map((b) => {
                const id = Number(b.id ?? b.Id ?? 0);
                return {
                    id,
                    title: String(b.title ?? b.Title ?? ''),
                    isbn: String(b.isbn ?? b.Isbn ?? ''),
                    physicalPrice: Number(b.physicalPrice ?? b.PhysicalPrice ?? 80000),
                    stockCount: Number(b.stockCount ?? b.StockCount ?? 0),
                    reorderLevel: thresholdMap.get(id) ?? 5,
                };
            });
        } catch {
            return [];
        }
    },
};
