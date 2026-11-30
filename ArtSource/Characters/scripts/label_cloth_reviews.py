"""Host-only contact-sheet labels, assembled from the original individual head/pose renders."""
from pathlib import Path
from PIL import Image,ImageDraw
import json
ROOT=Path(__file__).resolve().parents[1];NAMES=['Member_A_v2','Member_B','Member_C','Member_D','Member_E','Coach_A','Coach_B']
def main():
    for name in NAMES:
        report=json.loads((ROOT/'review'/(name+'_cloth_check.json')).read_text());order=report['order'];w,h=448,560
        sheet=Image.new('RGB',(120+len(order)*w,2*(h+40)),(36,40,46));draw=ImageDraw.Draw(sheet)
        for row,view in enumerate(['game','back']):
            draw.text((8,row*(h+40)+45),'Behind + above\n40 degrees' if row==0 else 'Behind\nshoulder height',fill='white')
            for col,pose in enumerate(order):
                info=report['poses'][pose];x=120+col*w;y=row*(h+40)
                draw.text((x+8,y+6),f'{pose}\nframe {info["frame"]} | poke {info["poke_through_vertices"]}',fill='white')
                with Image.open(ROOT/'review'/(name+'_'+pose+'_'+view+'.png')) as im:sheet.paste(im.convert('RGB'),(x,y+40))
        sheet.save(ROOT/'review'/(name+'_cloth_check.png'))
    sheet=Image.new('RGB',(120+7*512,2*548),(36,40,46));d=ImageDraw.Draw(sheet)
    for row,view in enumerate(['top','game']):
        d.text((8,row*548+50),'Straight\nabove' if row==0 else 'Game view\nfrom behind',fill='white')
        for col,name in enumerate(NAMES):
            x=120+col*512;y=row*548;d.text((x+8,y+10),name,fill='white')
            with Image.open(ROOT/'review'/(name+'_head_'+view+'.png')) as im:sheet.paste(im.convert('RGB'),(x,y+36))
    sheet.save(ROOT/'review/Heads_from_above.png')
if __name__=='__main__':main()
