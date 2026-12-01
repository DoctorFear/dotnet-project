export enum OrderStatus {
    Pending = 1,
    Confirmed = 2,
    Prepared = 3,
    Shipping = 4,
    Completed = 5,
    Failed = 6,
    ReturnRequested = 7,
    ReturnApproved = 8,
    Returned = 9
}

export const isPhysicalOrder = (order?: Order | null): boolean => {
    if (!order?.orderItems?.length) return true;
    return order.orderItems.some((item) => {
        const type = String(item.purchaseType ?? '').toLowerCase();
        return type === '1' || type === 'physical' || (!item.purchaseType && !item.rentalDuration);
    });
};

export const getAllowedNextStatuses = (currentStatus: OrderStatus, order?: Order | null): OrderStatus[] => {
    const next: OrderStatus[] = [];
    if (currentStatus === OrderStatus.Pending) {
        if (order && !isPhysicalOrder(order)) {
            next.push(OrderStatus.Completed);
        } else {
            next.push(OrderStatus.Confirmed);
        }
    }
    if (currentStatus === OrderStatus.ReturnApproved) {
        next.push(OrderStatus.Returned);
    }
    if (currentStatus !== OrderStatus.Failed) {
        next.push(OrderStatus.Failed);
    }
    return next;
};

export const isValidStatusTransition = (
    currentStatus: OrderStatus,
    newStatus: OrderStatus,
    order?: Order | null
): boolean => getAllowedNextStatuses(currentStatus, order).includes(newStatus);

export interface OrderItem {
    id: number;
    bookId: number;
    book?: { 
        id?: number;
        title: string; 
        coverImg?: string;
        author?: string;
    };
    quantity: number;
    unitPrice: number;
    purchaseType?: number | string;
    rentalDuration?: number | string | null;
    rentalStartDate?: string | null;
    rentalEndDate?: string | null;
}

export interface Order {
    id: number;
    user?: { id: number; fullName: string; email?: string; phoneNumber?: string | null } | null;
    orderDate: string;
    updatedAt?: string;
    subTotal?: number;
    discountAmount?: number;
    finalAmount: number;
    shippingAddress?: string;
    status: OrderStatus;
    isPaid: boolean;
    packingIssue?: string;
    orderItems: OrderItem[];
    payUrl?: string;
    completedAt?: string | null;
    returnDeadline?: string | null;
    failureReason?: string | null;
    paymentMethod?: string | null;
    returnInfo?: OrderReturnInfo | null;
    reviews?: OrderHistoryReview[];
    rewardPoints?: number;
    presentationScenario?: number | null;
    pointStatus?: 'Pending' | 'Available' | 'Cancelled' | null;
    pointAvailableAt?: string | null;
    receiptConfirmedAt?: string | null;
}

export interface OrderReturnInfo {
    reason: string;
    description: string;
    imageUrls: string[];
    videoUrl?: string | null;
    outcome?: 'rejected' | 'collection_failed' | null;
    outcomeReason?: string | null;
}

export interface OrderHistoryReview {
    bookId: number;
    itemId?: number;
    rating: number;
    content: string;
    reason?: string;
    isHidden?: boolean;
}

export interface PagedResult<T> {
    items: T[];
    pageNumber: number;
    pageSize: number;
    totalCount: number;
}

export interface OrderHistoryFilters {
    bookTitle?: string;
    fromDate?: string;
    toDate?: string;
    orderType?: 'all' | 'physical' | 'online' | 'mixed';
    statusGroup?: 'all' | 'preparing' | 'shipping' | 'completed' | 'returns';
    sortBy?: 'newest' | 'oldest' | 'price_asc' | 'price_desc';
}