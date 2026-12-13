package app.avto.poll;

import java.time.*;
import java.time.format.DateTimeFormatter;
import java.util.Locale;
import java.util.Random;

final class Plan {
    static final ZoneId MSK=ZoneId.of("Europe/Moscow");
    static final DateTimeFormatter DATE=DateTimeFormatter.ofPattern("dd.MM",Locale.ROOT);
    static final DateTimeFormatter CLOCK=DateTimeFormatter.ofPattern("dd.MM HH:mm:ss",Locale.ROOT);
    final int start,end,step,low,high;
    Plan(int start,int end,int step,int low,int high) {
        if(start<0 || start>=end || end>=1440 || step<1 || step>120 ||
           low<0 || high<low || high>60 || end+high>=1440)
            throw new IllegalArgumentException("Проверьте время в пределах дня, шаг 1–120 и задержку 0–60 минут.");
        this.start=start; this.end=end; this.step=step; this.low=low; this.high=high;
    }
    static int minute(String s) {
        if(!s.matches("([01][0-9]|2[0-3]):[0-5][0-9]")) throw new IllegalArgumentException("Введите время в формате ЧЧ:ММ");
        return LocalTime.parse(s).toSecondOfDay()/60;
    }
    static String time(int m){return String.format(Locale.ROOT,"%02d:%02d",m/60,m%60);}
    static ZonedDateTime at(long millis){return Instant.ofEpochMilli(millis).atZone(MSK);}
    static String day(long millis){return at(millis).toLocalDate().toString();}
    static boolean weekday(ZonedDateTime t){return t.getDayOfWeek().getValue()<=5;}
    static long morning(LocalDate date,int minutes){return date.atStartOfDay(MSK).plusMinutes(minutes).toInstant().toEpochMilli();}
    boolean open(long now){
        ZonedDateTime t=at(now);
        int m=t.toLocalTime().toSecondOfDay()/60;
        return weekday(t) && m>=start && m<=end;
    }
    long next(long now,boolean done) {
        LocalDate d=at(now).toLocalDate();
        if(!done && weekday(at(now))) {
            if(now<morning(d,start)) return morning(d,start);
            if(now<morning(d,end)){
                long diff=(now-morning(d,start))/60000;
                return morning(d,Math.min(end,start+((int)diff/step+1)*step));
            }
        }
        do {d=d.plusDays(1);} while(d.getDayOfWeek().getValue()>5);
        return morning(d,start);
    }
    long target(long now,Random random){
        int max=high*60, min=low*60;
        return now+1000L*(min+random.nextInt(Math.max(1,max-min-5)));
    }
    long deadline(long now){
        return Math.min(now+high*60000L+(high==low?30000:0),morning(at(now).toLocalDate(),end+high+1));
    }
}
