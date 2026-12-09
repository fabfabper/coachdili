/** All URL paths of the app. Use these instead of string literals (also from features). */
export const routePaths = {
  home: '/',
  login: '/login',
  forgotPassword: '/forgot-password',
  /** Linked from the reset email (backend `PasswordResetEmailTemplate`): `?email=…&token=…&lang=…`. */
  resetPassword: '/reset-password',
  /** Linked from the invitation email (backend `ClientInvitationEmailTemplate`): `?userId=…&token=…&lang=…`. */
  invitation: '/invitation',
  trainerHome: '/trainer',
  trainerSettings: '/trainer/settings',
  trainerAvailability: '/trainer/availability',
  trainerClients: '/trainer/clients',
  trainerClientNew: '/trainer/clients/new',
  /** Route pattern; build URLs with `trainerClientPath(id)`. */
  trainerClient: '/trainer/clients/:clientId',
  trainerClientEdit: '/trainer/clients/:clientId/edit',
  trainerProducts: '/trainer/products',
  trainerProductNew: '/trainer/products/new',
  /** Route pattern; build URLs with `trainerProductEditPath(id)`. */
  trainerProductEdit: '/trainer/products/:productId/edit',
  trainerOrders: '/trainer/orders',
  /** `?view=day|week&date=yyyy-MM-dd` (both optional: this week). */
  trainerCalendar: '/trainer/calendar',
  trainerAppointmentsToReview: '/trainer/appointments/to-review',
  clientHome: '/client',
  clientProfile: '/client/profile',
  clientShop: '/client/shop',
  /** Linked from the appointment emails (backend `AppointmentBookedEmailTemplate`, …). `?past=1&page=…`. */
  clientAppointments: '/client/appointments',
  /** `?clientPackageId=…` (book with credit) or `?packageId=…` (book & pay), `&month=…&day=yyyy-MM-dd&start=…`. */
  clientBook: '/client/book',
  /** Linked from the purchase confirmation email (backend `PurchaseConfirmationEmailTemplate`). */
  clientPackages: '/client/packages',
  /** Stripe success URL (backend `CheckoutUrls`): `?orderId=…`. */
  checkoutSuccess: '/checkout/success',
  /** Stripe cancel URL (backend `CheckoutUrls`): `?orderId=…`. */
  checkoutCancelled: '/checkout/cancelled',
} as const;

export function trainerClientPath(clientId: string): string {
  return routePaths.trainerClient.replace(':clientId', encodeURIComponent(clientId));
}

export function trainerClientEditPath(clientId: string): string {
  return routePaths.trainerClientEdit.replace(':clientId', encodeURIComponent(clientId));
}

export function trainerProductEditPath(productId: string): string {
  return routePaths.trainerProductEdit.replace(':productId', encodeURIComponent(productId));
}
