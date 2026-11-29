export type LibrarySortBy = 'last_read' | 'purchased_desc' | 'expiring_soon';
export type LibrarySubFilter = 'all' | 'reading' | 'owned' | 'rented';

export interface LibraryBookApiDto {
    bookId: number;
    title: string;
    author: string;
    coverImg: string;
    type: 'owned' | 'rented';
    isExpired: boolean;
    rentalExpiresAt: string | null;
    remainingDays: number;
    remainingHours: number;
    lastReadPage: number;
    totalPages: number;
    lastReadProgress: number;
    lastReadAt: string | null;
    purchasedAt: string;
    hasPublishedEbook: boolean;
    canRenew: boolean;
    renewBlockedReason: string | null;
    weeklyRentalPrice: number;
    monthlyRentalPrice: number;
    yearlyRentalPrice: number;
}

export interface LibraryBook {
    id: string;
    bookId: number;
    title: string;
    author: string;
    coverImg: string;
    type: 'owned' | 'rented';
    rentExpireDays?: number;
    rentalExpiresAt: string | null;
    remainingDays: number;
    remainingHours: number;
    isExpired?: boolean;
    lastReadPage: number;
    totalPages: number;
    lastReadProgress?: number;
    lastReadAt: string | null;
    purchasedAt: string;
    hasPublishedEbook: boolean;
    canRenew: boolean;
    renewBlockedReason: string | null;
    weeklyRentalPrice: number;
    monthlyRentalPrice: number;
    yearlyRentalPrice: number;
}

export interface LibraryAccessResult {
    hasAccess: boolean;
    isExpired: boolean;
    accessType: 'owned' | 'rented' | null;
    rentalExpiresAt: string | null;
    lastReadPage: number;
    totalPages: number;
    message: string;
    book: LibraryBook | null;
}

export interface UpdateReadingProgressPayload {
    lastReadPage: number;
    totalPages: number;
}
