export interface Article {
  name: string;
  title: string;
  uri: string;
  content: string;
  publishTime?: string;
  read: boolean;
  source: string;
  canChangeReadState: boolean;
}

export interface ArticleSourceCount {
  source: string;
  articleCount: number;
  unreadCount: number;
}

export interface SummarizeArticlesResponse {
  sourceCounts: ArticleSourceCount[];
}

export interface ListArticlesResponse {
  articles: Article[];
  totalSize: number;
  nextPageToken: string;
}

export interface Feed {
  name: string;
  uri: string;
  displayName: string;
  canManage: boolean;
}

export interface ListFeedsResponse {
  feeds: Feed[];
  nextPageToken: string;
}

export interface CheckFeedAccessResponse {
  canSubscribe: boolean;
}

export interface RefreshFeedResponse {
  processedArticleCount: number;
}

export type ReaderScope =
  | { kind: 'unread' }
  | { kind: 'today' }
  | { kind: 'all' }
  | { kind: 'source'; source: string };

export interface SourceEntry {
  source: string;
  label: string;
  uri?: string;
  canManage: boolean;
  isSubscribed: boolean;
  feed?: Feed;
  articleCount: number;
  unreadCount: number;
}

export type ActiveDialog =
  | { kind: 'add-feed' }
  | { kind: 'rename-feed'; feed: Feed }
  | { kind: 'unsubscribe-feed'; feed: Feed }
  | null;

export type LayoutMode = 'wide' | 'medium' | 'narrow';
