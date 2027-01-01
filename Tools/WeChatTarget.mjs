import fs from 'node:fs'
import path from 'node:path'
import {fileURLToPath} from 'node:url'

export const prefix='wxgame/PatternSanctuary'
const file=new URL('./WeChatTarget.json',import.meta.url)
export const offline=!fs.existsSync(file)
const config=offline ? {app:'wx0000000000000000',envId:'offline',origin:'https://offline.invalid'}
    : JSON.parse(fs.readFileSync(file,'utf8').replace(/^\uFEFF/,''))
export const {app,envId,origin}=config
if(!offline && (![app,envId,origin].every(v=>typeof v==='string') ||
    !/^wx[0-9a-f]{16}$/.test(app) || app==='wx0000000000000000' ||
    !/^[a-z0-9][a-z0-9-]+$/.test(envId) || envId==='offline' ||
    !/^https:\/\/[a-z0-9-]+(?:\.[a-z0-9-]+)+$/.test(origin) || origin.endsWith('.invalid')))
    throw Error('请填写 Tools/WeChatTarget.json 中的小游戏 AppID、CloudBase 环境 ID 和 HTTPS 域名（不带路径）')
export const cdn=origin+'/'+prefix
if(process.argv[1] && path.resolve(process.argv[1])===fileURLToPath(import.meta.url))
    console.log(JSON.stringify({app,envId,cdn,offline}))
