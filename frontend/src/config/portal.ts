export type PortalMode = 'all' | 'member' | 'admin';

const rawMode = import.meta.env.VITE_PORTAL_MODE;

// Defaults to 'all' locally so 1 localhost serves both Member & Admin portals
export const portalMode: PortalMode =
    rawMode === 'admin' || rawMode === 'member' ? rawMode : 'all';

export const isMemberPortal = portalMode === 'all' || portalMode === 'member';
export const isAdminPortal = portalMode === 'all' || portalMode === 'admin';
export const isAdminOnlyDomain = portalMode === 'admin';