package app.avto.poll;

import android.app.*;
import android.app.Notification;
import android.content.*;
import android.os.PowerManager;
import org.drinkless.tdlib.TdApi.*;
import java.util.Random;
import java.util.concurrent.*;

public final class Worker extends Service {
    private static final String CHANNEL="poll";
    private SharedPreferences p;
    private PowerManager.WakeLock lock;
    private volatile boolean cancelled;
    private final ExecutorService queue=Executors.newSingleThreadExecutor();
    private Future<?> job;
    private Notification notice(String s){
        return new Notification.Builder(this,CHANNEL).setSmallIcon(R.drawable.icon).setContentTitle("Практика")
            .setContentText(s).setOnlyAlertOnce(true).setContentIntent(PendingIntent.getActivity(this,0,
              new Intent(this,Main.class),PendingIntent.FLAG_IMMUTABLE)).build();
    }
    private void report(String text) {
        Alarm.log(this,text);
        try {getSystemService(NotificationManager.class).notify(2,notice(text));}catch(SecurityException ignored){}
    }
    @Override public void onCreate(){
        p=Alarm.prefs(this);
        getSystemService(NotificationManager.class).createNotificationChannel(
            new NotificationChannel(CHANNEL,"Проверки опросов",NotificationManager.IMPORTANCE_LOW));
        lock=getSystemService(PowerManager.class).newWakeLock(PowerManager.PARTIAL_WAKE_LOCK,"avto:check");
    }
    @Override public int onStartCommand(Intent intent,int flags,int id){
        startForeground(1,notice("Проверяю опрос"));
        if(job==null || job.isDone()){
            lock.acquire(65*60*1000L);
            job=queue.submit(()->{
                try {check();}
                catch(InterruptedException ignored){Thread.currentThread().interrupt();}
                catch(Throwable e){if(active())report(e.getClass()==Exception.class?e.getMessage():"Не удалось проверить опрос. Проверьте сеть и вход.");}
                finally {stopSelf();}
            });
        }
        return START_NOT_STICKY;
    }
    private boolean active(){return !cancelled && p.getBoolean("on",false);}
    private static long now(){return System.currentTimeMillis();}
    private void finishDay(String message){
        p.edit().remove("message").remove("due").remove("limit").commit();
        Alarm.schedule(this,Alarm.plan(p).next(now(),true));
        report(message);
    }
    private void check() throws Exception {
        Plan plan=Alarm.plan(p);
        if(!active())return;
        if(Plan.day(now()).equals(p.getString("attempt",""))){finishDay("Сегодня попытка уже была");return;}
        long id=p.getLong("message",0),due=p.getLong("due",0),limit=p.getLong("limit",0);
        if(id!=0 && now()>=limit){
            p.edit().remove("message").remove("due").remove("limit").commit();
            if(Plan.day(limit).equals(Plan.day(now()))){finishDay("Время ответа истекло");return;}
            id=0;
        }
        if(id==0 && !plan.open(now()))return;
        Telegram.connect(this);
        for(int i=0;i<80 && !Telegram.ready() && active();i++)Thread.sleep(250);
        if(!active())return;
        if(!Telegram.ready())throw new Exception("Проверьте вход в Telegram");
        long group=p.getLong("groupId",0),author=p.getLong("authorId",0);
        if(group==0||author==0)throw new Exception("Выберите группу и автора");
        if(id==0){
            Message m=Telegram.today(group,author,now());
            if(!active())return;
            if(m==null){Alarm.log(this,"Опрос пока не найден");return;}
            if(!Telegram.safe(Telegram.poll(m))){finishDay("Опрос недоступен или голос уже отдан");return;}
            long detected=now();
            if(!plan.open(detected))return;
            id=m.id; due=plan.target(detected,new Random());limit=plan.deadline(detected);
            synchronized(Alarm.class){
                if(!active())return;
                if(!p.edit().putLong("message",id).putLong("due",due).putLong("limit",limit).commit())return;
                Alarm.schedule(this,Math.max(due,now()+15000));
            }
            String text="Ответ в "+Plan.CLOCK.format(Plan.at(due))+" МСК";
            Alarm.log(this,text);
            startForeground(1,notice(text));
        }
        while(active() && now()<due)Thread.sleep(Math.min(3000,Math.max(1,due-now())));
        if(!active())return;
        if(now()>=limit){finishDay("Время ответа истекло");return;}
        Message m=Telegram.today(group,author,now());
        if(m==null || m.id!=id || !Telegram.safe(Telegram.poll(m))){finishDay("Опрос изменился или голос уже отдан");return;}
        synchronized(Alarm.class){
            if(!active() || now()<due || now()>=limit || p.getLong("message",0)!=id)return;
            if(!p.edit().putString("attempt",Plan.day(now())).remove("message").remove("due").remove("limit").commit())return;
            Alarm.schedule(this,plan.next(now(),true));
        }
        if(!active())return;
        try {
            Telegram.call(new SetPollAnswer(group,id,new int[]{0}));
            Poll after=Telegram.poll(Telegram.call(new GetMessage(group,id)));
            report(after!=null && after.options.length==1 && after.options[0].isChosen?
                "Telegram подтвердил ответ «Приступил»":"Запрос отправлен. Проверьте отметку в Telegram.");
        }catch(Exception e){report("Голос не подтверждён. Проверьте опрос вручную.");}
    }
    @Override public void onDestroy(){
        cancelled=true;queue.shutdownNow();
        if(lock!=null && lock.isHeld())lock.release();
        super.onDestroy();
    }
    @Override public void onTimeout(int id,int type){stopSelf();}
    @Override public android.os.IBinder onBind(Intent intent){return null;}
}

