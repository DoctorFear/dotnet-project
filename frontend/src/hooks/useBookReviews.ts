import { useEffect, useState } from 'react';
import { getBookReviews, getBookReviewSummary } from '../services/bookService';
import type { BookReviewData, BookReviewSummaryData } from '../types/book';

// Quản lý danh sách đánh giá phân trang, tổng quan điểm và bộ lọc theo số sao.
export const useBookReviews = (id: number) => {
    const [page, setPage] = useState(1);
    const [ratingFilter, setRatingFilter] = useState<number | null>(null);
    const [items, setItems] = useState<BookReviewData[]>([]);
    const [totalCount, setTotalCount] = useState(0);
    const [summary, setSummary] = useState<BookReviewSummaryData | null>(null);
    const [error, setError] = useState('');
    const [isLoading, setIsLoading] = useState(true);

    // Tải thống kê số sao độc lập để không nhấp nháy khi chuyển trang hoặc đổi bộ lọc.
    useEffect(() => {
        let active = true;
        getBookReviewSummary(id)
            .then((result) => {
                if (active) setSummary(result);
            })
            .catch(() => {
                if (active) setSummary(null);
            });
        return () => {
            active = false;
        };
    }, [id]);

    useEffect(() => {
        let active = true;
        void Promise.resolve().then(() => {
            if (active) {
                setIsLoading(true);
                setError('');
            }
        });
        getBookReviews(id, page, ratingFilter)
            .then((result) => {
                if (active) {
                    setItems(result.items);
                    setTotalCount(result.totalCount);
                }
            })
            .catch((reason) => {
                if (active) setError(reason instanceof Error ? reason.message : 'Không thể tải đánh giá.');
            })
            .finally(() => {
                if (active) setIsLoading(false);
            });
        return () => {
            active = false;
        };
    }, [id, page, ratingFilter]);

    const selectRatingFilter = (rating: number | null) => {
        setRatingFilter(rating);
        setPage(1);
    };

    return {
        items,
        totalCount,
        summary,
        ratingFilter,
        selectRatingFilter,
        page,
        setPage,
        error,
        isLoading,
    };
};

export const getReviewImages = (json: string | null): string[] => {
    try {
        const images: unknown = JSON.parse(json || '[]');
        return Array.isArray(images) ? images.filter((url): url is string => typeof url === 'string' && /^https?:\/\//i.test(url)) : [];
    } catch { return []; }
};
