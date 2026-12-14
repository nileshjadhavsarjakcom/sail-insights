/**
 * A module-specific application configured on the common SAIL Insights engine.
 * Applications differ only by configuration (datasets, dashboards, reports live in SQL Server);
 * module folders hold presentation choices and any module-specific extensions.
 */
export interface ApplicationModule {
  key: string
  accent: string
  emoji: string
  tagline: string
}
