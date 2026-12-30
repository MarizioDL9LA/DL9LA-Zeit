# zeichnet zeit.ico und die Bilder für den Installer
from PIL import Image, ImageDraw, ImageFont
import sys
def verlauf(w,h,a=(20,128,115),b=(38,100,165)):
    i=Image.new("RGB",(w,h)); d=ImageDraw.Draw(i)
    for y in range(h):
        for_=None
    for x in range(w+h):
        t=x/(w+h); d.line([(x,0),(x-h,h)],fill=tuple(int(a[k]+(b[k]-a[k])*t) for k in range(3)),width=2)
    return i
def zeichen(d,x,y,s,c=(255,255,255),dick=2.6):
    e=s/32; w=max(1,round(dick*e))
    def bog(l,o,r,u,a,b): d.arc([x+l*e-w/2,y+o*e-w/2,x+r*e+w/2,y+u*e+w/2],a,b,fill=c,width=w)
    bog(8.5,8.5,23.5,23.5,0,360)
    pts=[(16,11.8),(16,16),(19,17.8)]; pts=[(x+a*e,y+b*e) for a,b in pts]
    d.line(pts,fill=c,width=w,joint="curve")
    for p in pts: d.ellipse([p[0]-w/2,p[1]-w/2,p[0]+w/2,p[1]+w/2],fill=c)
    bog(3.5,3.5,28.5,28.5,-38,38); bog(3.5,3.5,28.5,28.5,142,218)
def symbol(n):
    g=1024; i=verlauf(g,g).convert("RGBA"); m=Image.new("L",(g,g),0); ImageDraw.Draw(m).rounded_rectangle([0,0,g-1,g-1],radius=230,fill=255); i.putalpha(m)
    zeichen(ImageDraw.Draw(i),62,62,900,dick=3.2 if n<=32 else 2.6); return i.resize((n,n),Image.LANCZOS)
gr=[16,20,24,32,40,48,64,128,256]
b=[symbol(n) for n in gr]; b[-1].save("zeit.ico",sizes=[(n,n) for n in gr],append_images=b[:-1]); b[-1].save("bilder/zeichen.png")
F="/usr/share/fonts/opentype/inter/Inter-%s.otf"
def links():
    k=4; i=verlauf(164*k,314*k); d=ImageDraw.Draw(i); zeichen(d,32*k,60*k,100*k,dick=1.7)
    d.text((82*k,186*k),"DL9LA Zeit",font=ImageFont.truetype(F%"Bold",22*k),fill="white",anchor="mm")
    d.text((82*k,210*k),"Genaue Uhr für FT8",font=ImageFont.truetype(F%"Regular",12*k),fill=(225,240,245),anchor="mm")
    d.text((82*k,294*k),"made by DL9LA",font=ImageFont.truetype(F%"Regular",11*k),fill=(205,228,236),anchor="mm")
    i.resize((164*2,314*2),Image.LANCZOS).save("links.bmp")
def oben():
    k=4; i=verlauf(150*k,57*k); d=ImageDraw.Draw(i); zeichen(d,8*k,9*k,40*k)
    d.text((54*k,28*k),"DL9LA Zeit",font=ImageFont.truetype(F%"Bold",15*k),fill="white",anchor="lm"); i.resize((300,114),Image.LANCZOS).save("oben.bmp")
links(); oben()
