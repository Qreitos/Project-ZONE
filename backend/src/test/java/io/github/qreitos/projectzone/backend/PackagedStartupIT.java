package io.github.qreitos.projectzone.backend;

import io.github.qreitos.projectzone.backend.support.PostgreSqlTestResource;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.io.TempDir;
import org.junit.jupiter.params.ParameterizedTest;
import org.junit.jupiter.params.provider.MethodSource;

import java.io.IOException;
import java.net.URI;
import java.nio.file.Files;
import java.nio.file.Path;
import java.sql.DriverManager;
import java.util.List;
import java.util.Map;
import java.util.Properties;
import java.util.UUID;
import java.util.concurrent.TimeUnit;
import java.util.stream.Stream;

import static org.junit.jupiter.api.Assertions.*;

class PackagedStartupIT {
    private static final Path JAR = Path.of("target/quarkus-app/quarkus-run.jar").toAbsolutePath();
    private static final List<String> REQUIRED = List.of("ZONE_DB_URL", "ZONE_DB_USER", "ZONE_DB_PASSWORD");

    @TempDir Path work;

    private ProcessBuilder launcher() {
        var builder = new ProcessBuilder(Path.of(System.getProperty("java.home"), "bin", "java").toString(),
                "-Dquarkus.http.port=0", "-Dquarkus.profile=prod", "-jar", JAR.toString());
        builder.environment().clear();
        return builder.directory(work.toFile()).redirectErrorStream(true)
                .redirectOutput(work.resolve("startup.log").toFile());
    }

    private String output(String secret) throws IOException {
        String log = Files.readString(work.resolve("startup.log"));
        assertFalse(log.contains(secret), "Startup output exposed database credentials");
        return log;
    }

    static Stream<String> invalidSettings() {
        return Stream.concat(Stream.of("all missing", "inactive"),
                REQUIRED.stream().flatMap(key -> Stream.of(key + " missing", key + " empty", key + " blank")));
    }

    @ParameterizedTest
    @MethodSource
    void invalidSettings(String scenario) throws Exception {
        var builder = launcher();
        String secret = UUID.randomUUID().toString();
        String key = scenario.split(" ")[0];
        var env = builder.environment();
        if (!scenario.equals("all missing")) {
            env.putAll(Map.of("ZONE_DB_URL", "jdbc:postgresql://127.0.0.1:1/unreachable",
                    "ZONE_DB_USER", "synthetic", "ZONE_DB_PASSWORD", secret));
            if (scenario.equals("inactive")) {
                env.put("QUARKUS_DATASOURCE_ACTIVE", "false");
            } else if (scenario.endsWith("missing")) {
                env.remove(key);
            } else {
                env.put(key, scenario.endsWith("empty") ? "" : "   ");
            }
        }
        var process = builder.start();
        try {
            assertTrue(process.waitFor(30, TimeUnit.SECONDS), "Invalid configuration started a server");
            assertEquals(1, process.exitValue());
            String log = output(secret);
            assertFalse(log.contains("Listening on:"));
            assertTrue(log.contains(scenario.equals("inactive") ? "Required datasource is inactive"
                    : "Missing required database setting " + (key.equals("all") ? REQUIRED.getFirst() : key)));
        } finally {
            stop(process);
        }
    }

    @Test
    void conflictingSourcesCannotRedirectMigration() throws Exception {
        var resource = new PostgreSqlTestResource();
        try {
            var settings = resource.start();
            var config = new Properties();
            try (var input = Files.newInputStream(Path.of(URI.create(settings.get("quarkus.config.locations"))))) {
                config.load(input);
            }
            String url = settings.get("ZONE_DB_URL");
            String password = config.getProperty("ZONE_DB_PASSWORD");
            String other = url.substring(0, url.lastIndexOf('/') + 1) + "zone_guard";
            try (var db = DriverManager.getConnection(url, "zone_test", password);
                 var sql = db.createStatement()) {
                sql.execute("CREATE DATABASE zone_guard");
            }
            try (var db = DriverManager.getConnection(other, "zone_test", password);
                 var sql = db.createStatement()) {
                sql.execute("CREATE TABLE marker (id integer primary key)");
                sql.execute("INSERT INTO marker VALUES (17)");
                var directory = Files.createDirectory(work.resolve("config"));
                Files.writeString(directory.resolve("application.properties"),
                        "%prod.quarkus.flyway.jdbc-url=" + other + "\n");
                // First exercise the application guard with valid credentials for both databases.
                // Without the pre-migration check Flyway would write to zone_guard.
                var conflict = launcher();
                conflict.environment().putAll(Map.of("ZONE_DB_URL", url, "ZONE_DB_USER", "zone_test",
                        "QUARKUS_FLYWAY_USERNAME", "zone_test", "QUARKUS_FLYWAY_MIGRATE_AT_START", "true"));
                var secretFile = Files.createTempFile(work, "zone-conflict-", ".properties");
                Files.writeString(secretFile, "ZONE_DB_PASSWORD=" + password
                        + "\nquarkus.flyway.password=${ZONE_DB_PASSWORD}\n");
                conflict.command().add(1, "-Dquarkus.config.locations=" + secretFile.toUri());
                var rejected = conflict.start();
                try {
                    assertTrue(rejected.waitFor(30, TimeUnit.SECONDS));
                    assertEquals(1, rejected.exitValue());
                    assertTrue(output(password).contains("Conflicting database setting ZONE_DB_URL"));
                } finally {
                    stop(rejected);
                    Files.deleteIfExists(secretFile);
                }

                // Now repeat with the same generated configuration used by @QuarkusIntegrationTest.
                Files.writeString(directory.resolve("application-prod.properties"),
                        "quarkus.datasource.jdbc.url=" + other + "\nquarkus.flyway.jdbc-url=" + other + "\n"
                                + "quarkus.flyway.username=zone_test\nquarkus.flyway.password=${ZONE_DB_PASSWORD}\n");
                var builder = launcher();
                builder.environment().put("QUARKUS_FLYWAY_JDBC_URL", other);
                builder.environment().put("QUARKUS_DATASOURCE_JDBC_URL", other);
                builder.command().add(1, "-Dquarkus.flyway.jdbc-url=" + other);
                builder.command().add(1, "-Dquarkus.datasource.jdbc.url=" + other);
                settings.forEach((key, value) -> builder.command().add(1, "-D" + key + "=" + value));
                var process = builder.start();
                try {
                    long end = System.nanoTime() + TimeUnit.SECONDS.toNanos(30);
                    while (process.isAlive() && System.nanoTime() < end && !output(password).contains("Listening on:")) {
                        Thread.sleep(100);
                    }
                    assertTrue(output(password).contains("Listening on:"), "Isolated application failed to start");
                } finally {
                    stop(process);
                }
                output(password);
                try (var rows = sql.executeQuery("""
                        SELECT to_regnamespace('zone') IS NULL,
                            to_regclass('public.flyway_schema_history') IS NULL,
                            (SELECT array_agg(id) = ARRAY[17] FROM marker)
                        """)) {
                    assertTrue(rows.next() && rows.getBoolean(1) && rows.getBoolean(2) && rows.getBoolean(3));
                }
            }
            try (var db = DriverManager.getConnection(url, "zone_test", password);
                 var sql = db.createStatement();
                 var rows = sql.executeQuery("SELECT count(*) FROM flyway_schema_history WHERE success AND version='1'")) {
                assertTrue(rows.next());
                assertEquals(1, rows.getInt(1));
            }
        } finally {
            resource.stop();
        }
    }

    private static void stop(Process process) throws InterruptedException {
        process.destroy();
        if (!process.waitFor(5, TimeUnit.SECONDS)) {
            process.destroyForcibly().waitFor();
        }
    }
}
