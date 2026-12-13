/** GET /api/v1/search: grouped results of the site search. */
export interface SearchResultsDto {
  query: string;
  members: SearchMemberDto[];
  events: SearchEventDto[];
  quotes: SearchQuoteDto[];
  products: SearchProductDto[];
}

export interface SearchMemberDto {
  id: string;
  userName: string;
  fullName: string;
  profilePictureUrl: string | null;
}

export interface SearchEventDto {
  id: string;
  title: string;
  startDateTime: string;
  endDateTime: string;
  locationName: string | null;
}

export interface SearchQuoteDto {
  id: string;
  snippet: string;
  dateSaid: string;
}

export interface SearchProductDto {
  id: string;
  name: string;
  price: number;
}
