# Falsche Zeitserver zum Testen: 127.0.0.1, je Port ein Verhalten. Aufruf: ntpfake.py port:abstand[:stratum[:li[:verzug]]] ...
import socket,struct,sys,threading,time,random
# Die Windows-Uhr springt je nach Python nur alle 16 ms weiter: der größte Wert aus 0,1 s stammt vom Moment gleich nach einem Sprung
BASIS=max(time.time()-time.perf_counter() for ende in [time.perf_counter()+.1] for _ in iter(lambda: time.perf_counter()<ende,False))      # läuft unabhängig weiter, auch wenn das Programm die PC-Uhr nachführt
def lauf(port,ab,st,li,vz):
    ip="127.0.0.1"
    if port<100: ip="127.0.1.%d"%port; port=123      # 1..99 = eigene Adresse, richtiger Port
    s=socket.socket(socket.AF_INET,socket.SOCK_DGRAM); s.bind((ip,port))
    while True:
        try: d,a=s.recvfrom(512)
        except ConnectionResetError: continue      # Windows meldet so, dass der letzte Frager schon weg war
        zappel=random.gauss(0,.0004) if port==123 else 0
        def ntp(): t=BASIS+time.perf_counter()+ab+zappel+2208988800; return struct.pack(">II",int(t)&0xffffffff,int((t%1)*2**32))
        if st==99: s.sendto(b"\x24\x02"+b"\0"*46,a); continue      # gefälschte Antwort ohne unsere Zufallszahl
        time.sleep(vz/2); r=ntp(); p=struct.pack(">BBbb",li<<6|4<<3|4,st,6,-20)+struct.pack(">II",655,655)+(b"RATE" if st==0 else b"PTB\0")+r+d[40:48]+r+ntp(); time.sleep(vz/2); s.sendto(p,a)
for x in sys.argv[1:]:
    t=x.split(":")+["1","0","0.004"][len(x.split(":"))-2:]
    threading.Thread(target=lauf,args=(int(t[0]),float(t[1]),int(t[2]),int(t[3]),float(t[4])),daemon=True).start()
time.sleep(1e6)
