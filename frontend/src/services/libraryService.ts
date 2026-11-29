import type {
    LibraryAccessResult,
    LibraryBook,
    LibraryBookApiDto,
    UpdateReadingProgressPayload,
} from '../types/library';
import { requestApi } from './apiClient';

interface RawLibraryAccessDto {
    hasAccess: boolean;
    isExpired: boolean;
    accessType: 'owned' | 'rented' | null;
    rentalExpiresAt: string | null;
    lastReadPage: number;
    totalPages: number;
    message: string;
    book: LibraryBookApiDto | null;
}

// Chuyển đổi DTO từ backend sang model hiển thị trong Tủ sách cá nhân
const mapLibraryBook = (dto: LibraryBookApiDto): LibraryBook => ({
    id: String(dto.bookId),
    bookId: dto.bookId,
    title: dto.title,
    author: dto.author,
    coverImg: dto.coverImg,
    type: dto.type,
    rentExpireDays: dto.remainingDays,
    rentalExpiresAt: dto.rentalExpiresAt,
    remainingDays: dto.remainingDays,
    remainingHours: dto.remainingHours,
    isExpired: dto.isExpired,
    lastReadPage: dto.lastReadPage,
    totalPages: dto.totalPages,
    lastReadProgress: dto.lastReadProgress,
    lastReadAt: dto.lastReadAt,
    purchasedAt: dto.purchasedAt,
    hasPublishedEbook: dto.hasPublishedEbook,
    canRenew: dto.canRenew,
    renewBlockedReason: dto.renewBlockedReason,
    weeklyRentalPrice: dto.weeklyRentalPrice,
    monthlyRentalPrice: dto.monthlyRentalPrice,
    yearlyRentalPrice: dto.yearlyRentalPrice,
});

// Lấy danh sách sách thuộc tủ sách cá nhân từ server
export const getMyLibrary = async (): Promise<LibraryBook[]> => {
    const items = await requestApi<LibraryBookApiDto[]>('/library');
    return items.map(mapLibraryBook);
};

// Kiểm tra quyền đọc E-Book hợp lệ trực tiếp từ server (xử lý ngoại lệ E1)
export const checkLibraryBookAccess = async (
    bookId: number
): Promise<LibraryAccessResult> => {
    const res = await requestApi<RawLibraryAccessDto>(`/library/${bookId}/access`);
    return {
        hasAccess: res.hasAccess,
        isExpired: res.isExpired,
        accessType: res.accessType,
        rentalExpiresAt: res.rentalExpiresAt,
        lastReadPage: res.lastReadPage,
        totalPages: res.totalPages,
        message: res.message,
        book: res.book ? mapLibraryBook(res.book) : null,
    };
};

// Lưu tiến trình trang đang đọc về cơ sở dữ liệu
export const updateReadingProgress = async (
    bookId: number,
    payload: UpdateReadingProgressPayload
): Promise<LibraryBook> => {
    const updated = await requestApi<LibraryBookApiDto>(`/library/${bookId}/progress`, {
        method: 'PUT',
        body: JSON.stringify(payload),
    });
    return mapLibraryBook(updated);
};
