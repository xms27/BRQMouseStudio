import test from 'node:test';import assert from 'node:assert/strict';import {config,OAUTH_REDIRECT} from '../src/config.js';
const valid={DATABASE_URL:'mysql://mock',BRQ_LICENSE_ADMIN_EMAIL:'admin@example.test',MANUS_PROJECT_ID:'project-test',MANUS_OAUTH_PORTAL_URL:'https://portal.example.test',MANUS_OAUTH_API_URL:'https://api.example.test',MANUS_JWT_SECRET:'test-secret'};
test('accepts documented Manus OAuth environment contract and fixed callback',()=>{const c=config(valid);assert.equal(c.projectId,'project-test');assert.equal(c.oauthRedirectUrl,OAUTH_REDIRECT);assert.equal(c.oauthPortalUrl,valid.MANUS_OAUTH_PORTAL_URL);});
test('does not require manual OIDC, client-secret, session-secret, or encryption-key variables',()=>{assert.doesNotThrow(()=>config(valid));});
test('requires Manus supplied JWT secret and project identifiers',()=>{assert.throws(()=>config({...valid,MANUS_JWT_SECRET:''}),/Missing required/);assert.throws(()=>config({...valid,MANUS_PROJECT_ID:''}),/Missing required/);});
test('requires HTTPS OAuth endpoints',()=>{assert.throws(()=>config({...valid,MANUS_OAUTH_API_URL:'http://insecure.test'}),/HTTPS/);});
