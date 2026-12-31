from PIL import Image,ImageDraw,ImageFont
from pathlib import Path
root=Path(__file__).parent
def font(size):return ImageFont.truetype('C:/Windows/Fonts/msyhbd.ttc',size)
def sheet(names,labels,n,title,index):
 rows=len(names)//n
 board=Image.new('RGB',(n*556+32,rows*694+32),'#171a22')
 d=ImageDraw.Draw(board)
 for i,(name,label) in enumerate(zip(names,labels)):
  x=24+i%n*556;y=24+i//n*694
  board.paste(Image.open(root/(name+'.png')),(x,y))
  d.rectangle((x,y+600,x+539,y+677),fill='#262c38')
  d.text((x+24,y+637),str(i+index).zfill(2),font=font(27),anchor='lm',fill='#89caff')
  d.text((x+92,y+637),label,font=font(32),anchor='lm',fill='white')
  d.text((x+515,y+637),name.upper(),font=font(19),anchor='rm',fill='#bcc4d2')
 board.save(root/(title+'.png'))
 board.thumbnail((940,970));board.save(root/(title+'Small.png'))
sheet('Power Lean Agile Ape Hunch Round Scout Standard Titan'.split(),'壮硕型 高瘦型 敏捷型 猩猩型 驼背型 胖型 矮小型 正常型 巨人型'.split(),3,'Lineup',1)
sheet('Pear Brain Reach Mutant Orb'.split(),'梨形型 大头型 长臂型 非对称型 球形型'.split(),5,'Extra',10)
