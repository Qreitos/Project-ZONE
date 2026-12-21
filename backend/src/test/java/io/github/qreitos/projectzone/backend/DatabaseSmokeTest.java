package io.github.qreitos.projectzone.backend;

import io.github.qreitos.projectzone.backend.support.PostgreSqlTestResource;
import io.quarkus.test.common.QuarkusTestResource;
import io.quarkus.test.junit.QuarkusTest;
import io.quarkus.test.common.http.TestHTTPResource;
import io.restassured.path.json.JsonPath;
import jakarta.inject.Inject;
import org.eclipse.microprofile.config.inject.ConfigProperty;
import org.flywaydb.core.Flyway;
import org.flywaydb.core.api.exception.FlywayValidateException;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.parallel.Isolated;
import org.junit.jupiter.api.parallel.Execution;
import org.junit.jupiter.api.parallel.ExecutionMode;

import javax.sql.DataSource;
import java.net.URI;
import java.net.http.HttpClient;
import java.net.http.HttpRequest;
import java.net.http.HttpResponse;
import java.sql.DriverManager;
import java.sql.SQLException;
import java.time.Duration;
import java.util.UUID;

import static io.restassured.RestAssured.get;
import static org.hamcrest.Matchers.equalTo;
import static org.junit.jupiter.api.Assertions.*;

@QuarkusTest
@Isolated
@Execution(ExecutionMode.SAME_THREAD)
@QuarkusTestResource(PostgreSqlTestResource.class)
class DatabaseSmokeTest {
    @TestHTTPResource("/q/health/ready") URI readiness;
    @Inject DataSource pool;
    @Inject Flyway flyway;
    @ConfigProperty(name = "quarkus.datasource.jdbc.url") String url;
    @ConfigProperty(name = "quarkus.datasource.password") String password;
    @ConfigProperty(name = "quarkus.datasource.devservices.enabled") boolean datasourceDevServices;
    @ConfigProperty(name = "quarkus.compose.devservices.enabled") boolean composeDevServices;
    private String database;

    @BeforeEach
    void requireIsolatedDatabase() throws SQLException {
        assertTrue(url.matches("jdbc:postgresql://127[.]0[.]0[.]1:[0-9]+/zone_test_[a-f0-9]{32}"));
        assertFalse(url.contains(":15432/"));
        database = url.substring(url.lastIndexOf('/') + 1);
        try (var connection = flyway.getConfiguration().getDataSource().getConnection()) {
            assertEquals(url, connection.getMetaData().getURL());
        }
        try (var connection = pool.getConnection(); var query = connection.createStatement();
             var row = query.executeQuery("select current_database(), current_user, current_setting('server_version_num')")) {
            assertTrue(row.next());
            assertEquals(database, row.getString(1));
            assertEquals("zone_test", row.getString(2));
            assertEquals(180007, row.getInt(3));
        }
    }

    @Test
    void rejectsWrongPassword() {
        var failure = assertThrows(SQLException.class, () -> {
            try (var ignored = DriverManager.getConnection(url, "zone_test", UUID.randomUUID().toString())) {
                fail("Unexpected login");
            }
        });
        assertEquals("28P01", failure.getSQLState());
    }

    @Test
    void migrationIsValidAndIdempotent() throws SQLException {
        assertFalse(datasourceDevServices);
        assertFalse(composeDevServices);
        assertTrue(flyway.getConfiguration().isCleanDisabled());
        flyway.validate();
        assertEquals(0, flyway.migrate().migrationsExecuted);
        try (var connection = pool.getConnection(); var query = connection.createStatement();
             var row = query.executeQuery("""
                     SELECT to_regnamespace('zone') IS NOT NULL,
                       (SELECT count(*) FROM flyway_schema_history WHERE success AND version='1'),
                       (SELECT count(*) FROM information_schema.tables
                        WHERE table_schema IN ('zone','public') AND table_name <> 'flyway_schema_history')
                     """)) {
            assertTrue(row.next());
            assertTrue(row.getBoolean(1));
            assertEquals(1, row.getInt(2));
            assertEquals(0, row.getInt(3));
        }
    }

    @Test
    void detectsChecksumMismatch() throws SQLException {
        try (var connection = pool.getConnection(); var query = connection.createStatement()) {
            int checksum;
            try (var row = query.executeQuery("SELECT checksum FROM flyway_schema_history WHERE version='1'")) {
                assertTrue(row.next());
                checksum = row.getInt(1);
            }
            try {
                assertEquals(1, query.executeUpdate("UPDATE flyway_schema_history SET checksum=checksum # 1 WHERE version='1'"));
                var error = assertThrows(FlywayValidateException.class, flyway::validate);
                assertTrue(error.getMessage().contains("checksum mismatch"));
            } finally {
                query.executeUpdate("UPDATE flyway_schema_history SET checksum=" + checksum + " WHERE version='1'");
            }
        }
        flyway.validate();
    }

    @Test
    void readinessTracksDatabaseAvailability() throws SQLException, InterruptedException {
        try (var client = HttpClient.newHttpClient()) {
            checkOutageAndRecovery(client);
        }
    }

    private void checkOutageAndRecovery(HttpClient client) throws SQLException, InterruptedException {
        String adminUrl = url.substring(0, url.lastIndexOf('/')) + "/postgres";
        long deadline;
        try (var admin = DriverManager.getConnection(adminUrl, "zone_test", password);
             var query = admin.createStatement()) {
            // The database identifier is restricted to the generated test name in requireIsolatedDatabase.
            String alter = "ALTER DATABASE " + database + " ALLOW_CONNECTIONS ";
            try {
                query.execute(alter + "false");
                query.execute("SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname='" + database + "'");
                get("/q/health/live").then().statusCode(200).body("status", equalTo("UP"));
                get("/q/health/ready").then().statusCode(503).body("status", equalTo("DOWN"));
            } finally {
                query.execute(alter + "true");
                deadline = System.nanoTime() + Duration.ofSeconds(20).toNanos();
            }
        }
        // The pool may still be invalidating connections killed by PostgreSQL.
        while (true) {
            var request = HttpRequest.newBuilder(readiness).timeout(remaining(deadline)).build();
            var response = client.sendAsync(request, HttpResponse.BodyHandlers.ofString())
                    .orTimeout(remaining(deadline).toNanos(), java.util.concurrent.TimeUnit.NANOSECONDS).join();
            remaining(deadline);
            if (response.statusCode() != 503) {
                assertEquals(200, response.statusCode());
                assertEquals("UP", new JsonPath(response.body()).getString("status"));
                remaining(deadline);
                return;
            }
            Thread.sleep(Duration.ofNanos(Math.min(250_000_000L, remaining(deadline).toNanos())));
        }
    }

    private static Duration remaining(long deadline) {
        long nanos = deadline - System.nanoTime();
        assertTrue(nanos > 0, "Readiness did not recover within 20 seconds");
        return Duration.ofNanos(nanos);
    }
}
