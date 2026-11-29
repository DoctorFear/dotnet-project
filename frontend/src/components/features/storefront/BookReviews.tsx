import { useEffect } from 'react';
import { BadgeCheck, CalendarDays, Star } from 'lucide-react';
import { getReviewImages, useBookReviews } from '../../../hooks/useBookReviews';
import { workflowDate } from '../../../utils/workflowPresentation';
import BookPagination from '../../common/BookPagination';
import StarRating from '../../common/StarRating';
import styles from './BookReviews.module.css';

const STAR_LEVELS = [5, 4, 3, 2, 1] as const;

export default function BookReviews({
    bookId,
    onCountChange,
}: {
    bookId: number;
    onCountChange?: (bookId: number, count: number) => void;
}) {
    const reviews = useBookReviews(bookId);

    // Đồng bộ tổng lượt đánh giá về tab tiêu đề, tránh bị ghi đè khi đang lọc theo mức sao.
    useEffect(() => {
        if (reviews.summary) {
            onCountChange?.(bookId, reviews.summary.totalReviews);
            return;
        }
        if (!reviews.isLoading && !reviews.error && reviews.ratingFilter === null) {
            onCountChange?.(bookId, reviews.totalCount);
        }
    }, [bookId, onCountChange, reviews.summary, reviews.isLoading, reviews.error, reviews.ratingFilter, reviews.totalCount]);

    const totalReviews = reviews.summary?.totalReviews ?? (reviews.ratingFilter === null ? reviews.totalCount : 0);
    const averageRating = reviews.summary?.averageRating ?? 0;
    const breakdown = reviews.summary?.ratingBreakdown ?? {};
    const getStarCount = (star: number) => breakdown[String(star)] ?? 0;

    return (
        <div>
            <section className={styles.summaryBox} aria-label="Tổng quan và bộ lọc đánh giá">
                <div className={styles.summaryScore}>
                    <div className={styles.scoreRow}>
                        <strong className={styles.scoreValue}>{averageRating.toFixed(1)}</strong>
                        <span className={styles.scoreMax}>/ 5</span>
                    </div>
                    <div className={styles.scoreStars} aria-label={`Trung bình ${averageRating.toFixed(1)} trên 5 sao`}>
                        {[1, 2, 3, 4, 5].map((index) => (
                            <Star
                                key={index}
                                size={16}
                                fill={index <= Math.round(averageRating) ? 'currentColor' : 'none'}
                                className={index <= Math.round(averageRating) ? undefined : styles.starEmpty}
                            />
                        ))}
                    </div>
                    <span className={styles.scoreCount}>{totalReviews} đánh giá</span>
                </div>

                <div className={styles.filterPanel}>
                    <div className={styles.filterChips} role="group" aria-label="Lọc đánh giá theo số sao">
                        <button
                            type="button"
                            className={`${styles.filterChip} ${reviews.ratingFilter === null ? styles.filterChipActive : ''}`}
                            aria-pressed={reviews.ratingFilter === null}
                            onClick={() => reviews.selectRatingFilter(null)}
                        >
                            Tất cả ({totalReviews})
                        </button>
                        {STAR_LEVELS.map((star) => (
                            <button
                                key={star}
                                type="button"
                                className={`${styles.filterChip} ${reviews.ratingFilter === star ? styles.filterChipActive : ''}`}
                                aria-pressed={reviews.ratingFilter === star}
                                onClick={() => reviews.selectRatingFilter(star)}
                            >
                                <Star size={13} fill="currentColor" className={styles.chipStar} />
                                {star} sao ({getStarCount(star)})
                            </button>
                        ))}
                    </div>
                    <span className={styles.filterStatus} role="status">
                        Đang hiển thị {reviews.totalCount} đánh giá
                        {reviews.ratingFilter !== null ? ` mức ${reviews.ratingFilter} sao` : ''}
                    </span>
                </div>
            </section>

            {reviews.isLoading ? (
                <p className={styles.statusText} role="status">Đang tải đánh giá...</p>
            ) : reviews.error ? (
                <p role="alert" className={styles.errorText}>{reviews.error}</p>
            ) : reviews.items.length === 0 ? (
                reviews.ratingFilter !== null ? (
                    <div className={styles.emptyFilter}>
                        <p>Chưa có đánh giá {reviews.ratingFilter} sao cho sách này.</p>
                        <button
                            type="button"
                            className={styles.resetFilterBtn}
                            onClick={() => reviews.selectRatingFilter(null)}
                        >
                            Xem tất cả đánh giá
                        </button>
                    </div>
                ) : (
                    <p className={styles.emptyText}>Chưa có đánh giá cho sách này.</p>
                )
            ) : (
                <>
                    {reviews.items.map((review) => (
                        <article key={review.id} className={styles.review}>
                            <div className={styles.reviewHeader}>
                                <strong>{review.userFullName || 'Độc giả'}</strong>
                                {review.verificationLabel && (
                                    <span className={styles.verified}>
                                        <BadgeCheck size={14} />{review.verificationLabel}
                                    </span>
                                )}
                                <time className={styles.reviewDate} dateTime={review.createdAt}>
                                    <CalendarDays size={13} /> {workflowDate(review.createdAt)}
                                </time>
                            </div>
                            <div className={styles.ratingRow}>
                                <StarRating rating={review.rating} />
                            </div>
                            {review.title && <h4>{review.title}</h4>}
                            <p>{review.content}</p>
                            <div className={styles.images}>
                                {getReviewImages(review.imageUrls).map((url) => (
                                    <a key={url} href={url} target="_blank" rel="noreferrer">
                                        <img src={url} alt="Ảnh thực tế trong đánh giá" />
                                    </a>
                                ))}
                            </div>
                        </article>
                    ))}
                    {reviews.totalCount > 5 && (
                        <BookPagination
                            page={reviews.page}
                            pageSize={5}
                            totalCount={reviews.totalCount}
                            onPageChange={reviews.setPage}
                            onPageSizeChange={() => {}}
                            pageSizes={[5]}
                        />
                    )}
                </>
            )}
        </div>
    );
}
