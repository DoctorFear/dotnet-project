import type {
    AdminBookData,
    BookEditionUpload,
    BookReviewData,
    BookReviewSummaryData,
    BookData,
    BookDetailData,
    BookFilterParams,
    PagedResult,
    ProductData,
    SaveBookRequest,
} from '../types/book';
import { requestApi } from './apiClient';

// Ánh xạ thông tin sách và tên nhà xuất bản, thể loại cho giao diện khách hàng.
export const mapBookToProduct = (book: AdminBookData, publisherName?: string, categoryNames?: string[]): ProductData => ({
    ...book,
    publisher: publisherName ?? book.publisher,
    categories: categoryNames ?? book.categories,
});

const toQueryString = (filters: BookFilterParams) => {
    const query = new URLSearchParams();
    Object.entries(filters).forEach(([key, value]) => {
        if (value === undefined || value === null || value === '' || (Array.isArray(value) && value.length === 0)) return;
        if (Array.isArray(value)) {
            value.forEach((item) => query.append(key, String(item)));
            return;
        }
        query.set(key, String(value));
    });
    return query.toString();
};

export const getBooks = (filters: BookFilterParams = {}) => {
    const query = toQueryString(filters);
    return requestApi<PagedResult<BookData>>(`/Book${query ? `?${query}` : ''}`);
};

export const getBookById = (id: number) => requestApi<BookDetailData>(`/Book/${id}`);
export const getPublicationYears = () => requestApi<number[]>('/Book/publication-years');

export const createBook = (data: SaveBookRequest) => requestApi<BookDetailData>('/Book', {
    method: 'POST',
    body: JSON.stringify(data),
});

export const updateBook = (id: number, data: SaveBookRequest) => requestApi<BookDetailData>(`/Book/${id}`, {
    method: 'PUT',
    body: JSON.stringify(data),
});

export const deleteBook = (id: number) => requestApi<{ message: string }>(`/Book/${id}`, { method: 'DELETE' });

export const updateBookStatus = (id: number, status: BookData['status']) => requestApi<{ message: string }>(`/Book/${id}/status`, { method: 'PATCH', body: JSON.stringify(status) });

// Tải ảnh bìa/gallery lên server (chấp nhận JPG, PNG, WebP tối đa 5 MB).
export const uploadBookImage = async (file: File) => {
    const allowedTypes = ['image/jpeg', 'image/png', 'image/webp'];
    const maxFileSize = 5 * 1024 * 1024;
    if (!allowedTypes.includes(file.type) || file.size === 0 || file.size > maxFileSize) {
        throw new Error('Ảnh phải là JPG, PNG hoặc WebP và không lớn hơn 5 MB.');
    }

    const body = new FormData();
    body.append('file', file);
    return requestApi<{ fileUrl: string }>('/Book/upload-file?folder=books', {
        method: 'POST',
        body,
    });
};

export const uploadBookEdition = (bookId: number, file: File) => {
    if (!/\.(pdf|epub)$/i.test(file.name) || file.size > 100 * 1024 * 1024)
        throw new Error('Chỉ hỗ trợ PDF/EPUB, tối đa 100 MB.');
    const body = new FormData();
    body.append('bookId', String(bookId)); body.append('file', file);
    return requestApi<BookEditionUpload>('/EbookEditions/upload', { method: 'POST', body });
};
export const publishBookEdition = (editionId: number, presetType: number) => requestApi<{ message: string }>('/EbookEditions/' + editionId + '/publish', { method: 'POST', body: JSON.stringify({ presetType }) });

// Lấy danh sách đánh giá theo sách có phân trang và lọc số sao.
export const getBookReviews = (id: number, page: number, ratingFilter?: number | null) => {
    const query = new URLSearchParams({
        pageNumber: String(page),
        pageSize: '5',
    });
    if (ratingFilter !== undefined && ratingFilter !== null) {
        query.set('ratingFilter', String(ratingFilter));
    }
    return requestApi<PagedResult<BookReviewData>>(`/Reviews/book/${id}?${query.toString()}`);
};

// Lấy tổng quan điểm đánh giá và số lượng theo từng mức sao (1-5 sao).
export const getBookReviewSummary = (id: number) =>
    requestApi<BookReviewSummaryData>(`/Reviews/book/${id}/summary`);
