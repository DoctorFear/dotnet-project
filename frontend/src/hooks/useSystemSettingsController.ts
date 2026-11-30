import { useEffect, useRef, useState } from 'react';
import { useUser } from '../context/UserContext';
import { getSystemSettings, restoreSystemSettings, saveSystemSettings } from '../services/systemSettingsService';
import type { SystemSettings } from '../types/systemSettings';
import { useToastNotifications } from './useToastNotifications';

// Quản lý tải, kiểm tra ràng buộc và lưu cấu hình hệ thống (Admin sửa, Staff chỉ đọc).
export const useSystemSettingsController = () => {
    const { user } = useUser();
    const isReadOnly = user?.role !== 'Admin';
    const [settings, setSettings] = useState<SystemSettings | null>(null);
    const [initialSettings, setInitialSettings] = useState<SystemSettings | null>(null);
    const [fieldErrors, setFieldErrors] = useState<Record<string, string>>({});
    const [error, setError] = useState('');
    const [isBusy, setIsBusy] = useState(false);
    const [restoreOpen, setRestoreOpen] = useState(false);
    const busy = useRef(false);
    const notifications = useToastNotifications();

    useEffect(() => {
        let active = true;
        getSystemSettings()
            .then((result) => {
                if (active) {
                    setSettings(result);
                    setInitialSettings(result);
                }
            })
            .catch((reason) => {
                if (active) setError(reason.message);
            });
        return () => {
            active = false;
        };
    }, []);

    const change = (key: keyof SystemSettings, value: number) => {
        if (isReadOnly) return;
        setSettings((current) => (current ? { ...current, [key]: value } : current));
        setFieldErrors((prev) => {
            if (!prev[key]) return prev;
            const updated = { ...prev };
            delete updated[key];
            return updated;
        });
    };

    const cancel = () => {
        if (initialSettings) {
            setSettings({ ...initialSettings });
            setFieldErrors({});
            notifications.notify('Đã hủy bỏ các thay đổi vừa nhập.', 'info');
        }
    };

    const validateForm = (target: SystemSettings): Record<string, string> => {
        const errors: Record<string, string> = {};

        // 1. lowStockThreshold (1 - 100)
        if (!Number.isFinite(target.lowStockThreshold) || !Number.isInteger(target.lowStockThreshold) || target.lowStockThreshold < 1 || target.lowStockThreshold > 100) {
            errors.lowStockThreshold = 'Ngưỡng cảnh báo tồn kho phải là số nguyên từ 1 đến 100.';
        }

        // 2. maxReturnDays (>= 1)
        if (!Number.isFinite(target.maxReturnDays) || !Number.isInteger(target.maxReturnDays) || target.maxReturnDays < 1) {
            errors.maxReturnDays = 'Thời hạn tối đa yêu cầu hoàn hàng phải lớn hơn hoặc bằng 1 ngày.';
        }

        // 3. maxPointsPerOrder (0 - 1000)
        if (!Number.isFinite(target.maxPointsPerOrder) || !Number.isInteger(target.maxPointsPerOrder) || target.maxPointsPerOrder < 0 || target.maxPointsPerOrder > 1000) {
            errors.maxPointsPerOrder = 'Mức điểm sử dụng tối đa phải nằm trong khoảng từ 0 đến 1.000 F-Point.';
        }

        // 4. Point rates (0 - 100)
        if (!Number.isFinite(target.pointRateBronze) || target.pointRateBronze < 0 || target.pointRateBronze > 100) {
            errors.pointRateBronze = 'Tỉ lệ tích điểm phải nằm trong khoảng từ 0% đến 100%.';
        }
        if (!Number.isFinite(target.pointRateSilver) || target.pointRateSilver < 0 || target.pointRateSilver > 100) {
            errors.pointRateSilver = 'Tỉ lệ tích điểm phải nằm trong khoảng từ 0% đến 100%.';
        }
        if (!Number.isFinite(target.pointRateGold) || target.pointRateGold < 0 || target.pointRateGold > 100) {
            errors.pointRateGold = 'Tỉ lệ tích điểm phải nằm trong khoảng từ 0% đến 100%.';
        }

        // Hierarchy rule: Vàng >= Bạc >= Đồng
        if (!errors.pointRateSilver && target.pointRateSilver < target.pointRateBronze) {
            errors.pointRateSilver = 'Tỉ lệ tích điểm Hạng Bạc phải lớn hơn hoặc bằng Hạng Đồng.';
        }
        if (!errors.pointRateGold && target.pointRateGold < target.pointRateSilver) {
            errors.pointRateGold = 'Tỉ lệ tích điểm Hạng Vàng phải lớn hơn hoặc bằng Hạng Bạc.';
        }

        // 5. Member upgrade spending thresholds (>= 0 and Vàng >= Bạc >= Đồng)
        if (!Number.isFinite(target.memberUpgradeSpendingBronze) || target.memberUpgradeSpendingBronze < 0) {
            errors.memberUpgradeSpendingBronze = 'Mốc chi tiêu không được âm.';
        }
        if (!Number.isFinite(target.memberUpgradeSpendingSilver) || target.memberUpgradeSpendingSilver < 0) {
            errors.memberUpgradeSpendingSilver = 'Mốc chi tiêu không được âm.';
        } else if (target.memberUpgradeSpendingSilver < target.memberUpgradeSpendingBronze) {
            errors.memberUpgradeSpendingSilver = 'Mốc chi tiêu Hạng Bạc phải lớn hơn hoặc bằng Hạng Đồng.';
        }
        if (!Number.isFinite(target.memberUpgradeSpendingGold) || target.memberUpgradeSpendingGold < 0) {
            errors.memberUpgradeSpendingGold = 'Mốc chi tiêu không được âm.';
        } else if (target.memberUpgradeSpendingGold < target.memberUpgradeSpendingSilver) {
            errors.memberUpgradeSpendingGold = 'Mốc chi tiêu Hạng Vàng phải lớn hơn hoặc bằng Hạng Bạc.';
        }

        return errors;
    };

    const persist = async (restore: boolean) => {
        if (isReadOnly || !settings || busy.current) return;

        if (!restore) {
            const errors = validateForm(settings);
            if (Object.keys(errors).length > 0) {
                setFieldErrors(errors);
                notifications.notify(Object.values(errors)[0], 'error');
                return;
            }
            setFieldErrors({});
        }

        busy.current = true;
        setIsBusy(true);
        try {
            if (restore) {
                await restoreSystemSettings();
            } else {
                await saveSystemSettings(settings);
            }

            const saved = await getSystemSettings();
            localStorage.setItem('catalog-stock-policy-version', String(Date.now()));
            window.dispatchEvent(new Event('catalog-stock-policy-changed'));
            setSettings(saved);
            setInitialSettings(saved);
            setFieldErrors({});
            setRestoreOpen(false);
            notifications.notify(
                restore ? 'Đã khôi phục cài đặt về giá trị mặc định!' : 'Cập nhật cấu hình cài đặt chung thành công!',
                'success'
            );
        } catch (reason) {
            notifications.notify(
                reason instanceof Error ? reason.message : 'Không thể lưu cài đặt.',
                'error'
            );
        } finally {
            busy.current = false;
            setIsBusy(false);
        }
    };

    return {
        settings,
        initialSettings,
        fieldErrors,
        error,
        isBusy,
        isReadOnly,
        restoreOpen,
        setRestoreOpen,
        notifications,
        change,
        cancel,
        save: () => persist(false),
        restore: () => persist(true),
    };
};
