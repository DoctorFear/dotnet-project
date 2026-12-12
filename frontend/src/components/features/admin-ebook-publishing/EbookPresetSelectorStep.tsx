import React from 'react';
import { Sparkles, Volume2 } from 'lucide-react';
import type { EbookPresetEnum } from '../../../types/ebookPublishing';
import styles from './EbookPublishingModal.module.css';

interface PresetOption {
    value: EbookPresetEnum;
    title: string;
    description: string;
    badge: string;
}

const presetGroups: PresetOption[] = [
    {
        value: 1,
        title: 'Trợ lý AI + Giọng đọc số (TTS)',
        description: 'Áp dụng cho cả PDF & EPUB: bật đầy đủ Trợ lý AI và Giọng đọc số.',
        badge: 'PDF / EPUB',
    },
    {
        value: 2,
        title: 'Chỉ Trợ lý AI (Không TTS)',
        description: 'Áp dụng cho cả PDF & EPUB: bật Trợ lý AI tra cứu nội dung, tắt Giọng đọc số.',
        badge: 'PDF / EPUB',
    },
    {
        value: 3,
        title: 'Đọc nguyên bản (Không AI & Không TTS)',
        description: 'Áp dụng cho cả PDF & EPUB (hoặc bản scan): chỉ hiển thị nội dung đọc.',
        badge: 'Đọc thường',
    },
];

interface Props {
    selectedPresetType: EbookPresetEnum;
    isBusy: boolean;
    onSelectPreset: (preset: EbookPresetEnum) => void;
}

export const EbookPresetSelectorStep: React.FC<Props> = ({
    selectedPresetType,
    isBusy,
    onSelectPreset,
}) => {
    return (
        <section className={styles.section} aria-labelledby="ebook-preset-step">
            <h3 id="ebook-preset-step">
                <span>2</span>Phân loại & Nhóm cấu hình ấn bản
            </h3>

            <div className={styles.documentTypes} role="radiogroup" aria-labelledby="ebook-preset-step">
                {presetGroups.map(group => {
                    const isSelected = selectedPresetType === group.value;
                    return (
                        <label
                            key={group.value}
                            className={`${styles.typeCard} ${isSelected ? styles.selected : ''}`}
                        >
                            <input
                                type="radio"
                                name="ebookPresetType"
                                value={group.value}
                                checked={isSelected}
                                onChange={() => onSelectPreset(group.value)}
                                disabled={isBusy}
                            />
                            <div>
                                <strong>{group.title}</strong>
                                <p>{group.description}</p>
                            </div>
                            <div>
                                {group.value === 3 ? (
                                    <span className={styles.readOnly}>Đọc thường (Không AI)</span>
                                ) : group.value === 2 ? (
                                    <div className={styles.capabilities}>
                                        <span><Sparkles size={11} style={{ display: 'inline', marginRight: 3 }} />Trợ lý AI</span>
                                    </div>
                                ) : (
                                    <div className={styles.capabilities}>
                                        <span><Sparkles size={11} style={{ display: 'inline', marginRight: 3 }} />Trợ lý AI</span>
                                        <span><Volume2 size={11} style={{ display: 'inline', marginRight: 3 }} />Giọng đọc số</span>
                                    </div>
                                )}
                            </div>
                        </label>
                    );
                })}
            </div>
        </section>
    );
};
