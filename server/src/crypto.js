import {createHash,createDecipheriv,createCipheriv,randomBytes,createPrivateKey,createPublicKey,generateKeyPairSync,hkdfSync} from 'node:crypto';
import {SignJWT,importJWK,jwtVerify} from 'jose';
const ALPHABET='23456789ABCDEFGHJKLMNPQRSTUVWXYZ';
export const sha256=s=>createHash('sha256').update(s).digest();
export function generateCode(){let out=''; for(let i=0;i<12;){const b=randomBytes(1)[0]; if(b>=224) continue; out+=ALPHABET[b%32]; i++;} return `BRQ-${out.slice(0,4)}-${out.slice(4,8)}-${out.slice(8,12)}`;}
export function normalizeCode(s){return String(s||'').toUpperCase().replaceAll(' ','');}
export function deriveEncryptionKey(secret,projectId){return Buffer.from(hkdfSync('sha256',Buffer.from(secret),Buffer.from(projectId),Buffer.from('brqmouse-license-key-encryption-v1'),32));}
export function encryptPrivateKey(privateKey,key){const iv=randomBytes(12),cipher=createCipheriv('aes-256-gcm',key,iv),data=Buffer.concat([cipher.update(privateKey.export({format:'der',type:'pkcs8'})),cipher.final()]);return [iv,cipher.getAuthTag(),data].map(x=>x.toString('base64url')).join('.');}
export function decryptPrivateKey(blob,key){const [iv,tag,data]=blob.split('.').map(x=>Buffer.from(x,'base64url'));if(!iv||iv.length!==12||tag?.length!==16||!data?.length)throw new Error('Invalid encrypted key');const d=createDecipheriv('aes-256-gcm',key,iv);d.setAuthTag(tag);return createPrivateKey({key:Buffer.concat([d.update(data),d.final()]),format:'der',type:'pkcs8'});}
export function generateLicenseKey(){return generateKeyPairSync('ec',{namedCurve:'prime256v1'}).privateKey;}
export function publicJwk(privateKey){const j=createPublicKey(privateKey).export({format:'jwk'});return {kty:j.kty,crv:j.crv,x:j.x,y:j.y,alg:'ES256',use:'sig',kid:createHash('sha256').update(j.x+j.y).digest('hex').slice(0,16)};}
export async function issueToken(privateKey,licenseId,deviceHash,days=30){const now=Math.floor(Date.now()/1000);return new SignJWT({lid:String(licenseId),deviceHash}).setProtectedHeader({alg:'ES256',kid:publicJwk(privateKey).kid}).setIssuedAt(now).setExpirationTime(now+days*86400).setIssuer('brqmouse-license').setAudience('brqmouse-client').sign(privateKey);}
export async function checkToken(token,jwk,deviceHash){const {payload}=await jwtVerify(token,await importJWK(jwk,'ES256'),{issuer:'brqmouse-license',audience:'brqmouse-client'});if(payload.deviceHash!==deviceHash)throw new Error('device_mismatch');return payload;}
