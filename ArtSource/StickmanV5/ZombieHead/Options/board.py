from PIL import Image,ImageDraw,ImageFont
sheet=Image.new('RGB',(1676,1384),'#15191F')
d=ImageDraw.Draw(sheet)
def font(n):return ImageFont.truetype('C:/Windows/Fonts/msyhbd.ttc',n)
for i,(name,label) in enumerate(zip(['JoBvxIUpZP','TX8r9WBXpe','VGtSTNRf2O','Moss','Ember','Linen'],['方块僵尸','空眼幽骨','裂齿骷髅','缝线独眼','熔裂感染','绷带亡灵'])):
 x=18+(i%3)*550;y=60+(i//3)*684
 if i%3==0:d.text((x,y-34),('01 — 03   /   现成模型   ·   QUATERNIUS   CC0' if not i else '04 — 06   /   原创圆头   ·   STICKMAN'),font=font(24),anchor='lm',fill='#b3d0e5')
 sheet.paste(Image.open(name+'.png'),(x,y))
 d.rectangle((x,y+540,x+539,y+612),fill='#252C36')
 d.text((x+25,y+574),str(i+1).zfill(2),font=font(31),fill='#96DEFF',anchor='lm')
 d.text((x+99,y+574),label,font=font(34),fill='white',anchor='lm')
sheet.save('Options.png')
sheet.thumbnail((940,820));sheet.save('small.png')
