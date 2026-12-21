package test.paker.ps012;
import android.app.Activity;
import android.os.Bundle;
import android.content.ContentResolver;
import android.content.Intent;
import android.widget.TextView;
import java.io.InputStream;
import java.nio.charset.StandardCharsets;

/** Test-only competing handler; no storage or network permissions. */
public class ReadPdf extends Activity {
    @Override public void onCreate(Bundle b) {
        super.onCreate(b);
        TextView t = new TextView(this);
        t.setTextSize(24);
        try (InputStream stream = getContentResolver().openInputStream(getIntent().getData())) {
            String pdf = new String(stream.readAllBytes(), StandardCharsets.US_ASCII);
            boolean read = pdf.startsWith("%PDF-1.4\n") && pdf.contains("Paker PDF example") && pdf.endsWith("%%EOF\n");
            boolean grant = (getIntent().getFlags() & Intent.FLAG_GRANT_READ_URI_PERMISSION) != 0 &&
                (getIntent().getFlags() & Intent.FLAG_GRANT_WRITE_URI_PERMISSION) == 0;
            boolean content = ContentResolver.SCHEME_CONTENT.equals(getIntent().getData().getScheme());
            t.setText(read && grant && content ? "PDF_READ_OK" : "PDF_READ_FAILED");
        } catch (Exception e) { t.setText("PDF_READ_FAILED"); }
        setContentView(t);
    }
}
