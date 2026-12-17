export const OAUTH_REDIRECT = 'https://brqmouse-ec7vgpt6.manus.space/api/auth/callback';
export function config(env=process.env) {
 const c={databaseUrl:env.DATABASE_URL,adminEmail:(env.BRQ_LICENSE_ADMIN_EMAIL||'').trim().toLowerCase(),
  projectId:env.MANUS_PROJECT_ID,oauthPortalUrl:env.MANUS_OAUTH_PORTAL_URL,oauthApiUrl:env.MANUS_OAUTH_API_URL,
  jwtSecret:env.MANUS_JWT_SECRET,oauthRedirectUrl:OAUTH_REDIRECT,licenseDays:Number(env.LICENSE_TOKEN_DAYS||30)};
 for (const k of ['databaseUrl','adminEmail','projectId','oauthPortalUrl','oauthApiUrl','jwtSecret']) if(!c[k]) throw new Error(`Missing required platform/config value: ${k}`);
 for(const u of [c.oauthPortalUrl,c.oauthApiUrl]) if(new URL(u).protocol!=='https:') throw new Error('OAuth URLs must use HTTPS');
 if(!Number.isInteger(c.licenseDays)||c.licenseDays<1||c.licenseDays>3650) throw new Error('Invalid LICENSE_TOKEN_DAYS');
 return c;
}
