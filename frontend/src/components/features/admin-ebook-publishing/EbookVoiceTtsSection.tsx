import React from 'react';
import { Volume2, Loader2, CheckCircle2, XCircle } from 'lucide-react';
import styles from './EbookPublishingModal.module.css';

interface Props {
    ttsEnabled: boolean;
    isScan: boolean;
    isBusy: boolean;
    isGeneratingTts: boolean;
    editionId: number | null;
    unit: string;
    onGenerateAudio: () => void;
}

export const EbookVoiceTtsSection: React.FC<Props> = ({
    ttsEnabled,
    isScan,
    isBusy,
    isGeneratingTts,
    editionId,
    unit,
    onGenerateAudio,
}) => {

    return (
        <section className={styles.section} aria-labelledby="ebook-tts-step">
            <h3 id="ebook-tts-step">
                <span>4</span>Cấu hình Giọng đọc số (E-Book Voice TTS)
            </h3>

            <div className={styles.features} style={{ marginBottom: '14px' }}>
                <div className={styles.feature} style={{ cursor: 'default' }}>
                    <div>
                        <strong>Kích hoạt Giọng đọc số (Text-to-Speech)</strong>
                        <p>
                            Tự động hiển thị trình phát âm thanh AI theo từng trang sách hoặc chương mục trên ứng dụng đọc của độc giả.
                        </p>
                    </div>
                    <div>
                        {!isScan && ttsEnabled ? (
                            <span className={styles.badgeSuccess} title="Tự động bật theo cấu hình chuẩn của Nhóm Văn học">
                                <CheckCircle2 size={12} style={{ display: 'inline', marginRight: 3 }} /> Bật mặc định
                            </span>
                        ) : (
                            <span className={styles.badgeNone} title="Phân loại hiện tại không áp dụng Giọng đọc số">
                                <XCircle size={12} style={{ display: 'inline', marginRight: 3 }} /> Không áp dụng
                            </span>
                        )}
                    </div>
                </div>
            </div>

            {!isScan && ttsEnabled ? (
                <>
                    {/* Thông số cấu hình mặc định chuẩn theo phân loại */}
                    <div className={styles.defaultConfigBox}>
                        <div className={styles.defaultConfigItem}>
                            <span className={styles.defaultConfigLabel}>Ngôn ngữ đọc mặc định</span>
                            <span className={styles.defaultConfigValue}>Tiếng Việt (Neural Voice)</span>
                        </div>
                        <div className={styles.defaultConfigItem}>
                            <span className={styles.defaultConfigLabel}>Đa giọng đọc tích hợp</span>
                            <span className={styles.defaultConfigValue}>Giọng Nữ & Giọng Nam</span>
                        </div>
                        <div className={styles.defaultConfigItem}>
                            <span className={styles.defaultConfigLabel}>Phạm vi số hóa mặc định</span>
                            <span className={styles.defaultConfigValue}>Toàn bộ các {unit} (Từ đầu đến cuối)</span>
                        </div>
                    </div>

                    <div className={styles.audioActions}>
                        <p>
                            Chuyên viên Staff có thể bấm tạo sẵn dữ liệu âm thanh AI hoặc nghe thử các câu đã sinh trên đám mây.
                        </p>
                        <div>
                            <button
                                type="button"
                                className={styles.outlineButton}
                                disabled={!editionId || isBusy}
                                onClick={onGenerateAudio}
                            >
                                {isGeneratingTts ? (
                                    <>
                                        <Loader2 size={14} className={styles.spinner} /> Đang tạo âm thanh...
                                    </>
                                ) : (
                                    <>
                                        <Volume2 size={14} /> Tạo giọng đọc AI
                                    </>
                                )}
                            </button>
                        </div>
                    </div>
                </>
            ) : (
                <div className={styles.disabledNoticeBox}>
                    <p style={{ margin: 0 }}>
                        {isScan
                            ? '● Nhóm tư liệu thị giác / scan nguyên bản: Giữ nguyên vẹn hình thức trực quan, không áp dụng chuyển đổi giọng đọc số theo chuẩn phân loại.'
                            : '● Nhóm tài liệu học thuật / chuyên ngành: Tập trung vào nội dung văn bản và tra cứu thuật ngữ với Trợ lý AI, không áp dụng Giọng đọc số theo chuẩn phân loại.'}
                    </p>
                </div>
            )}

        </section>
    );
};
