package io.github.qreitos.projectzone.backend.support;

import com.github.dockerjava.api.model.ExposedPort;
import com.github.dockerjava.api.model.PortBinding;
import com.github.dockerjava.api.model.Ports;
import io.quarkus.test.common.QuarkusTestResourceLifecycleManager;
import org.testcontainers.DockerClientFactory;
import org.testcontainers.dockerclient.EnvironmentAndSystemPropertyClientProviderStrategy;
import org.testcontainers.images.builder.Transferable;
import org.testcontainers.postgresql.PostgreSQLContainer;
import org.testcontainers.utility.DockerImageName;

import java.io.IOException;
import java.io.UncheckedIOException;
import java.net.URI;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.LinkOption;
import java.nio.file.Path;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.util.HexFormat;
import java.util.Map;
import java.util.UUID;
import java.util.logging.Level;
import java.util.logging.Logger;

public final class PostgreSqlTestResource implements QuarkusTestResourceLifecycleManager {
    private static final String IMAGE = "docker.io/library/postgres@sha256:d61945156bb80d74caf2b77220d826eca2c1bc4e28fc8d9a4b3b7addd490ad3d";
    private PostgreSQLContainer postgres;
    private Path credentials;

    @Override
    public Map<String, String> start() {
        // Testcontainers runs before Quarkus configures application logging.
        Logger.getLogger("org.testcontainers.shaded.com.github.dockerjava").setLevel(Level.WARNING);
        Logger.getLogger("com.github.dockerjava").setLevel(Level.WARNING);
        if (System.getenv("ZONE_TEST_RUN") != null) {
            var factory = DockerClientFactory.instance();
            URI selected = factory.getTransportConfig().getDockerHost();
            checkRuntime(System.getenv("DOCKER_HOST"), selected,
                    factory.isUsing(EnvironmentAndSystemPropertyClientProviderStrategy.class));
            try {
                Object inode = Files.getAttribute(Path.of(selected.getPath()), "unix:ino", LinkOption.NOFOLLOW_LINKS);
                if (!inode.toString().equals(System.getenv("ZONE_PODMAN_INODE"))) {
                    throw new IllegalStateException("Podman socket changed");
                }
            } catch (IOException failure) {
                throw new UncheckedIOException(failure);
            }
        }
        String run = System.getenv().getOrDefault("ZONE_TEST_RUN", UUID.randomUUID().toString());
        String password = UUID.randomUUID().toString();
        String database = "zone_test_" + UUID.randomUUID().toString().replace("-", "");
        postgres = new PostgreSQLContainer(DockerImageName.parse(IMAGE).asCompatibleSubstituteFor("postgres"));
        postgres.withDatabaseName(database).withUsername("zone_test").withPassword(password)
                .withLabel("zone.run", run)
                .withTmpFs(Map.of("/var/lib/postgresql", "rw"))
                .withCopyToContainer(Transferable.of(password, 0400), "/tmp/zone-postgres-password")
                .withEnv("POSTGRES_PASSWORD_FILE", "/tmp/zone-postgres-password")
                .withCreateContainerCmdModifier(command -> {
                    // docker-java logs the entire create command at DEBUG, including its environment.
                    command.withEnv(java.util.Arrays.stream(command.getEnv())
                            .filter(value -> !value.startsWith("POSTGRES_PASSWORD=")).toList());
                    command.getHostConfig().withPortBindings(
                            new PortBinding(Ports.Binding.bindIpAndPort("127.0.0.1", 0), ExposedPort.tcp(5432)));
                });
        try {
            recordFingerprint(password);
            postgres.start();
            var info = postgres.getDockerClient().inspectContainerCmd(postgres.getContainerId()).exec();
            var ports = info.getNetworkSettings().getPorts().getBindings().get(ExposedPort.tcp(5432));
            int port = postgres.getMappedPort(5432);
            if (ports.length != 1 || !"127.0.0.1".equals(ports[0].getHostIp()) || port == 15432) {
                throw new IllegalStateException("Expected a dedicated loopback PostgreSQL port");
            }
            // JDK 25 creates this owner-only on POSIX. Never put the secret in launcher arguments.
            credentials = Files.createTempFile("zone-test-", ".properties");
            credentials.toFile().deleteOnExit();
            String url = "jdbc:postgresql://127.0.0.1:" + port + "/" + database;
            // Take precedence over profile files, .env, environment and system properties.
            Files.writeString(credentials, """
                    config_ordinal=2147483647
                    ZONE_DB_URL=%s
                    ZONE_DB_USER=zone_test
                    ZONE_DB_PASSWORD=%s
                    quarkus.datasource.jdbc.url=${ZONE_DB_URL}
                    quarkus.datasource.username=${ZONE_DB_USER}
                    quarkus.datasource.password=${ZONE_DB_PASSWORD}
                    quarkus.flyway.jdbc-url=${ZONE_DB_URL}
                    quarkus.flyway.username=${ZONE_DB_USER}
                    quarkus.flyway.password=${ZONE_DB_PASSWORD}
                    quarkus.flyway.migrate-at-start=true
                    quarkus.flyway.clean-disabled=true
                    """.formatted(url, password));
            return Map.of(
                    "ZONE_DB_URL", url,
                    "quarkus.config.locations", credentials.toUri().toString(),
                    "quarkus.http.test-port", "0");
        } catch (IOException failure) {
            stop();
            throw new UncheckedIOException(failure);
        } catch (RuntimeException failure) {
            stop();
            throw failure;
        }
    }

    static void checkRuntime(String expected, URI selected, boolean explicit) {
        if (!explicit || expected == null || !expected.startsWith("unix:///run/user/")
                || !URI.create(expected).equals(selected)) {
            throw new IllegalStateException("Testcontainers did not select the verified Podman socket");
        }
    }

    private static void recordFingerprint(String password) throws IOException {
        String directory = System.getenv("ZONE_TEST_AUDIT");
        if (directory == null) return;
        try {
            byte[] digest = MessageDigest.getInstance("SHA-256").digest(password.getBytes(StandardCharsets.UTF_8));
            Files.createFile(Path.of(directory, HexFormat.of().formatHex(digest)));
        } catch (NoSuchAlgorithmException failure) {
            throw new IllegalStateException(failure);
        }
    }

    @Override
    public void stop() {
        try {
            if (postgres != null) postgres.stop();
        } finally {
            postgres = null;
            try {
                if (credentials != null) Files.deleteIfExists(credentials);
            } catch (IOException failure) {
                throw new UncheckedIOException(failure);
            }
        }
    }
}
