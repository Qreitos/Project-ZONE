package io.github.qreitos.projectzone.backend.support;

import org.junit.jupiter.api.Test;

import java.net.URI;

import static org.junit.jupiter.api.Assertions.assertThrows;

class RuntimeSelectionTest {
    @Test
    void refusesFallbackBeforeStartingPostgres() {
        String socket = "unix:///run/user/1000/podman/podman.sock";
        PostgreSqlTestResource.checkRuntime(socket, URI.create(socket), true);
        assertThrows(IllegalStateException.class, () ->
                PostgreSqlTestResource.checkRuntime(socket, URI.create("unix:///var/run/docker.sock"), true));
        assertThrows(IllegalStateException.class, () ->
                PostgreSqlTestResource.checkRuntime(socket, URI.create(socket), false));
    }
}
