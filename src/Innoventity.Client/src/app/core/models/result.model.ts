export interface Result<T> {
  success: boolean;
  data?: T;
  error?: string;
  /** Every message the API reported, when a request failed validation on several counts. */
  validationErrors?: string[];
}
