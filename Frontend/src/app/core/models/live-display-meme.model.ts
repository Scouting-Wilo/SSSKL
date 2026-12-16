/** A picture the live display shows between the product leaderboards. */
export interface LiveDisplayMemeDto {
  id: string;
  /** Relative API path, e.g. `/api/v1/blob/meme/image/{id}`: resolve with `resolveApiUrl`. */
  imageUrl: string;
  createdOn: string;
}
