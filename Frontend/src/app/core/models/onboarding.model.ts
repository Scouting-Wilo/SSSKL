/** GET /api/v1/applicationuser/me/onboarding: the steps a new member took, and whether they closed the checklist. */
export interface OnboardingDto {
  hasPasskey: boolean;
  hasPush: boolean;
  hasProfilePicture: boolean;
  hasCalendarFeed: boolean;
  dismissed: boolean;
}
