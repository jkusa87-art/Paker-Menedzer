package test.paker.ps012;
import android.app.Activity;
import android.os.Bundle;
import android.content.ContentResolver;
import android.content.Intent;
import android.widget.TextView;
import java.io.InputStream;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.util.Locale;

/** Test-only competing handler; no storage or network permissions. */
public class ReadPdf extends Activity {
    @Override public void onCreate(Bundle b) {
        super.onCreate(b);
        TextView t = new TextView(this);
        t.setTextSize(24);
        try (InputStream stream = getContentResolver().openInputStream(getIntent().getData())) {
            byte[] bytes = stream.readAllBytes();
            String pdf = new String(bytes, StandardCharsets.US_ASCII);
            boolean read = pdf.startsWith("%PDF-1.4\n") && pdf.contains("Paker PDF example") && pdf.endsWith("%%EOF\n");
            boolean grant = (getIntent().getFlags() & Intent.FLAG_GRANT_READ_URI_PERMISSION) != 0 &&
                (getIntent().getFlags() & Intent.FLAG_GRANT_WRITE_URI_PERMISSION) == 0;
            boolean content = ContentResolver.SCHEME_CONTENT.equals(getIntent().getData().getScheme());
            String mime = getIntent().getType();
            if ("application/zip".equals(mime) || "application/vnd.rar".equals(mime)) {
                String format = "application/zip".equals(mime) ? "ZIP" : "RAR";
                String expected = "ZIP".equals(format)
                    ? "24870ffe06829d9abdc3d1a8006732c970db0c3303bbe6fc4a880a324998c23d"
                    : "555f0f1558d2aef5d98b8902e52c7d7ea9c2243c34bb9aab2952d323d05123e9";
                StringBuilder hash = new StringBuilder();
                for (byte b1 : MessageDigest.getInstance("SHA-256").digest(bytes))
                    hash.append(String.format(Locale.ROOT, "%02x", b1 & 0xff));
                t.setText(format + (expected.equals(hash.toString()) && grant && content ? "_READ_OK" : "_READ_FAILED"));
            } else t.setText(read && grant && content ? "PDF_READ_OK" : "PDF_READ_FAILED");
        } catch (Exception e) { t.setText("PDF_READ_FAILED"); }
        setContentView(t);
    }
}
