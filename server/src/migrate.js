import {config as readConfig} from './config.js';import {createPool,migrate} from './db.js';
const c=readConfig(),pool=createPool(c.databaseUrl);try{await migrate(pool);console.log('Migrations complete');}finally{await pool.end();}
